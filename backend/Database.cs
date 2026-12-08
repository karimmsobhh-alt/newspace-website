using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Npgsql;
using NpgsqlTypes;

namespace NewSpace.Api;

public sealed class Database(NpgsqlDataSource source)
{
    public async Task InitializeAsync(string baseDirectory, string? adminEmail, string? adminPassword, bool resetAdmin, ContentValidator validator, PasswordService passwords, CancellationToken ct)
    {
        await using var connection = await source.OpenConnectionAsync(ct);
        await using var transaction = await connection.BeginTransactionAsync(ct);
        await Execute(connection, transaction, "SET LOCAL lock_timeout = '30s'; SELECT pg_advisory_xact_lock(910047631);", ct);
        await Execute(connection, transaction, "CREATE TABLE IF NOT EXISTS schema_migrations (version integer PRIMARY KEY, name text NOT NULL, checksum text NOT NULL, applied_at timestamptz NOT NULL DEFAULT now());", ct);
        var directory = Path.Combine(baseDirectory, "Migrations");
        if (!Directory.Exists(directory)) throw new SetupException("SQL migrations are missing from the application output. Rebuild with database/migrations present.");
        var migrations = Directory.GetFiles(directory, "*.sql").Order(StringComparer.Ordinal).ToArray();
        if (migrations.Length == 0) throw new SetupException("No SQL migrations were packaged.");
        foreach (var file in migrations)
        {
            var name = Path.GetFileName(file);
            if (!int.TryParse(name.Split('_')[0], out var version)) throw new SetupException("Migration filenames must start with a numeric version.");
            var sql = await File.ReadAllTextAsync(file, ct);
            var checksum = Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(sql)));
            await using var existing = new NpgsqlCommand("SELECT checksum FROM schema_migrations WHERE version=@v", connection, transaction);
            existing.Parameters.AddWithValue("v", version);
            var applied = await existing.ExecuteScalarAsync(ct) as string;
            if (applied is not null)
            {
                if (applied != checksum) throw new SetupException($"Migration {name} was changed after application. Restore it and add a new migration instead.");
                continue;
            }
            await Execute(connection, transaction, sql, ct);
            await using var record = new NpgsqlCommand("INSERT INTO schema_migrations(version,name,checksum) VALUES(@v,@n,@c)", connection, transaction);
            record.Parameters.AddWithValue("v", version); record.Parameters.AddWithValue("n", name); record.Parameters.AddWithValue("c", checksum);
            await record.ExecuteNonQueryAsync(ct);
        }

        await using var usersCommand = new NpgsqlCommand("SELECT count(*) FROM admin_users", connection, transaction);
        var users = (long)(await usersCommand.ExecuteScalarAsync(ct))!;
        if (users == 0 || resetAdmin)
        {
            if (!Input.IsEmail(adminEmail) || string.IsNullOrEmpty(adminPassword))
                throw new SetupException("Initial setup/reset requires explicit ADMIN_EMAIL and ADMIN_PASSWORD environment variables. No default account is created.");
            try { Input.ValidatePassword(adminPassword); }
            catch (InputException) { throw new SetupException("ADMIN_PASSWORD must contain 12–256 characters without control characters."); }
            var email = adminEmail!.ToLowerInvariant();
            var passwordHash = passwords.Hash(adminPassword);
            if (users == 0)
            {
                await using var create = new NpgsqlCommand("INSERT INTO admin_users(id,email,password_hash) VALUES(@id,@email,@hash)", connection, transaction);
                create.Parameters.AddWithValue("id", Guid.NewGuid()); create.Parameters.AddWithValue("email", email); create.Parameters.AddWithValue("hash", passwordHash);
                await create.ExecuteNonQueryAsync(ct);
            }
            else
            {
                await using var reset = new NpgsqlCommand("UPDATE admin_users SET password_hash=@hash,password_changed_at=now() WHERE email=@email RETURNING id", connection, transaction);
                reset.Parameters.AddWithValue("email", email); reset.Parameters.AddWithValue("hash", passwordHash);
                var result = await reset.ExecuteScalarAsync(ct);
                if (result is not Guid id) throw new SetupException("Reset refused: ADMIN_EMAIL does not match an existing administrator.");
                await using var revoke = new NpgsqlCommand("DELETE FROM admin_sessions WHERE user_id=@id", connection, transaction);
                revoke.Parameters.AddWithValue("id", id); await revoke.ExecuteNonQueryAsync(ct);
            }
        }

        await using var contentCommand = new NpgsqlCommand("SELECT published::text FROM site_content WHERE id=1", connection, transaction);
        var published = await contentCommand.ExecuteScalarAsync(ct) as string;
        var seedPath = Path.Combine(baseDirectory, "seed.json");
        JsonElement seed;
        if (File.Exists(seedPath))
        {
            try
            {
                using var parsed = JsonDocument.Parse(await File.ReadAllTextAsync(seedPath, ct), new JsonDocumentOptions { MaxDepth = 32 });
                seed = parsed.RootElement.Clone(); validator.SetTemplate(seed);
            }
            catch (Exception e) when (e is JsonException or InputException)
            { throw new SetupException("Packaged seed.json is invalid: " + (e is InputException ? e.Message : "invalid JSON.")); }
        }
        else if (published is not null)
        {
            using var parsed = JsonDocument.Parse(published); seed = parsed.RootElement.Clone(); validator.SetTemplate(seed);
        }
        else throw new SetupException("Initial setup requires content/seed.json. Rebuild/publish after the bilingual seed content is available.");
        if (published is null)
        {
            await using var insert = new NpgsqlCommand("INSERT INTO site_content(id,draft,published) VALUES(1,@doc,@doc); INSERT INTO content_revisions(id,version,document) VALUES(@id,1,@doc)", connection, transaction);
            insert.Parameters.AddWithValue("doc", NpgsqlDbType.Jsonb, seed.GetRawText()); insert.Parameters.AddWithValue("id", Guid.NewGuid());
            await insert.ExecuteNonQueryAsync(ct);
        }
        await transaction.CommitAsync(ct);
    }

    private static async Task Execute(NpgsqlConnection connection, NpgsqlTransaction transaction, string sql, CancellationToken ct)
    {
        await using var command = new NpgsqlCommand(sql, connection, transaction) { CommandTimeout = 60 };
        await command.ExecuteNonQueryAsync(ct);
    }

    public async Task<bool> IsReadyAsync(CancellationToken ct)
    {
        try
        {
            await using var command = source.CreateCommand("SELECT 1"); command.CommandTimeout = 3;
            return Convert.ToInt32(await command.ExecuteScalarAsync(ct)) == 1;
        }
        catch (Exception e) when (e is NpgsqlException or TimeoutException) { return false; }
    }

    public async Task<JsonElement> PublicContentAsync(CancellationToken ct)
    {
        await using var command = source.CreateCommand("SELECT published::text FROM site_content WHERE id=1");
        var text = (string?)await command.ExecuteScalarAsync(ct) ?? throw new InvalidOperationException("Content not initialized.");
        using var doc = JsonDocument.Parse(text); return doc.RootElement.Clone();
    }

    public async Task<ContentResponse> ContentAsync(CancellationToken ct)
    {
        await using var command = source.CreateCommand("SELECT draft::text,draft_version,published_version,updated_at FROM site_content WHERE id=1");
        await using var reader = await command.ExecuteReaderAsync(ct);
        if (!await reader.ReadAsync(ct)) throw new InvalidOperationException("Content not initialized.");
        return ReadContent(reader);
    }

    private static ContentResponse ReadContent(NpgsqlDataReader reader)
    {
        using var document = JsonDocument.Parse(reader.GetString(0));
        return new(document.RootElement.Clone(), reader.GetInt64(1), reader.GetInt64(2), reader.GetDateTime(3));
    }

    public async Task<ContentResponse?> SaveContentAsync(JsonElement document, long expected, CancellationToken ct)
    {
        await using var command = source.CreateCommand("UPDATE site_content SET draft=@doc,draft_version=draft_version+1,updated_at=now() WHERE id=1 AND draft_version=@version RETURNING draft::text,draft_version,published_version,updated_at");
        command.Parameters.AddWithValue("doc", NpgsqlDbType.Jsonb, document.GetRawText()); command.Parameters.AddWithValue("version", expected);
        await using var reader = await command.ExecuteReaderAsync(ct);
        return await reader.ReadAsync(ct) ? ReadContent(reader) : null;
    }

    public async Task<ContentResponse?> PublishAsync(long expected, Guid adminId, CancellationToken ct)
    {
        await using var connection = await source.OpenConnectionAsync(ct);
        await using var transaction = await connection.BeginTransactionAsync(ct);
        await using var lockCommand = new NpgsqlCommand("SELECT draft::text,draft_version FROM site_content WHERE id=1 AND draft_version=@version FOR UPDATE", connection, transaction);
        lockCommand.Parameters.AddWithValue("version", expected);
        string document;
        await using (var reader = await lockCommand.ExecuteReaderAsync(ct))
        {
            if (!await reader.ReadAsync(ct)) return null;
            document = reader.GetString(0);
        }
        await using var revision = new NpgsqlCommand("INSERT INTO content_revisions(id,version,document,published_by) VALUES(@id,@version,@doc,@user) ON CONFLICT(version) DO NOTHING", connection, transaction);
        revision.Parameters.AddWithValue("id", Guid.NewGuid()); revision.Parameters.AddWithValue("version", expected);
        revision.Parameters.AddWithValue("doc", NpgsqlDbType.Jsonb, document); revision.Parameters.AddWithValue("user", adminId);
        await revision.ExecuteNonQueryAsync(ct);
        await using var publish = new NpgsqlCommand("UPDATE site_content SET published=@doc,published_version=@version,updated_at=now() WHERE id=1 RETURNING draft::text,draft_version,published_version,updated_at", connection, transaction);
        publish.Parameters.AddWithValue("version", expected); publish.Parameters.AddWithValue("doc", NpgsqlDbType.Jsonb, document);
        ContentResponse response;
        await using (var reader = await publish.ExecuteReaderAsync(ct))
        { if (!await reader.ReadAsync(ct)) throw new InvalidOperationException("Publication failed."); response = ReadContent(reader); }
        await transaction.CommitAsync(ct); return response;
    }

    public async Task<List<RevisionResponse>> RevisionsAsync(int take, int offset, CancellationToken ct)
    {
        await using var command = source.CreateCommand("SELECT id,version,published_at FROM content_revisions ORDER BY published_at DESC,id DESC LIMIT @take OFFSET @offset");
        command.Parameters.AddWithValue("take", take); command.Parameters.AddWithValue("offset", offset);
        await using var reader = await command.ExecuteReaderAsync(ct); var revisions = new List<RevisionResponse>();
        while (await reader.ReadAsync(ct)) revisions.Add(new(reader.GetGuid(0), reader.GetInt64(1), reader.GetDateTime(2)));
        return revisions;
    }

    public async Task<ContentResponse?> RestoreAsync(Guid revisionId, long expected, CancellationToken ct)
    {
        await using var command = source.CreateCommand("UPDATE site_content s SET draft=r.document,draft_version=s.draft_version+1,updated_at=now() FROM content_revisions r WHERE s.id=1 AND s.draft_version=@version AND r.id=@id RETURNING s.draft::text,s.draft_version,s.published_version,s.updated_at");
        command.Parameters.AddWithValue("version", expected); command.Parameters.AddWithValue("id", revisionId);
        await using var reader = await command.ExecuteReaderAsync(ct);
        return await reader.ReadAsync(ct) ? ReadContent(reader) : null;
    }

    public async Task<(string Token, DateTime ExpiresAt, string Email)?> LoginAsync(string email, string password, PasswordService passwords, CancellationToken ct)
    {
        await using var connection = await source.OpenConnectionAsync(ct);
        await using var transaction = await connection.BeginTransactionAsync(ct);
        // The row lock serializes login with password changes/reset: old credentials cannot create a surviving session.
        await using var select = new NpgsqlCommand("SELECT id,email,password_hash FROM admin_users WHERE email=@email FOR UPDATE", connection, transaction);
        select.Parameters.AddWithValue("email", email);
        AdminUser? user = null;
        await using (var reader = await select.ExecuteReaderAsync(ct))
        { if (await reader.ReadAsync(ct)) user = new(reader.GetGuid(0), reader.GetString(1), reader.GetString(2)); }
        if (!passwords.Verify(user?.PasswordHash, password) || user is null) return null;
        var token = SessionAuthenticationHandler.NewToken(); var expiresAt = DateTime.UtcNow.AddHours(8);
        await using var insert = new NpgsqlCommand("DELETE FROM admin_sessions WHERE token_hash IN (SELECT token_hash FROM admin_sessions WHERE expires_at<=now() LIMIT 5000); INSERT INTO admin_sessions(token_hash,user_id,expires_at) VALUES(@token,@id,@expires)", connection, transaction);
        insert.Parameters.AddWithValue("token", SHA256.HashData(Encoding.UTF8.GetBytes(token))); insert.Parameters.AddWithValue("id", user.Id); insert.Parameters.AddWithValue("expires", expiresAt);
        await insert.ExecuteNonQueryAsync(ct); await transaction.CommitAsync(ct);
        return (token, expiresAt, user.Email);
    }

    public async Task<SessionUser?> FindSessionAsync(byte[] tokenHash, CancellationToken ct)
    {
        await using var command = source.CreateCommand("SELECT u.id,u.email FROM admin_sessions s JOIN admin_users u ON u.id=s.user_id WHERE s.token_hash=@hash AND s.expires_at>now()");
        command.Parameters.AddWithValue("hash", tokenHash);
        await using var reader = await command.ExecuteReaderAsync(ct);
        return await reader.ReadAsync(ct) ? new(reader.GetGuid(0), reader.GetString(1)) : null;
    }

    public async Task LogoutAsync(byte[] tokenHash, CancellationToken ct)
    {
        await using var command = source.CreateCommand("DELETE FROM admin_sessions WHERE token_hash=@hash"); command.Parameters.AddWithValue("hash", tokenHash);
        await command.ExecuteNonQueryAsync(ct);
    }

    public async Task<bool> ChangePasswordAsync(Guid userId, string currentPassword, string newPassword, PasswordService passwords, CancellationToken ct)
    {
        await using var connection = await source.OpenConnectionAsync(ct);
        await using var transaction = await connection.BeginTransactionAsync(ct);
        await using var select = new NpgsqlCommand("SELECT password_hash FROM admin_users WHERE id=@id FOR UPDATE", connection, transaction);
        select.Parameters.AddWithValue("id", userId);
        var hash = await select.ExecuteScalarAsync(ct) as string;
        if (!passwords.Verify(hash, currentPassword) || hash is null) return false;
        await using var update = new NpgsqlCommand("UPDATE admin_users SET password_hash=@hash,password_changed_at=now() WHERE id=@id; DELETE FROM admin_sessions WHERE user_id=@id", connection, transaction);
        update.Parameters.AddWithValue("hash", passwords.Hash(newPassword)); update.Parameters.AddWithValue("id", userId);
        await update.ExecuteNonQueryAsync(ct); await transaction.CommitAsync(ct); return true;
    }

    public async Task<Guid> CreateInquiryAsync(InquiryRequest request, CancellationToken ct)
    {
        var id = Guid.NewGuid();
        await using var command = source.CreateCommand("INSERT INTO inquiries(id,name,email,organization,service,phone,message,locale) VALUES(@id,@name,@email,@organization,@service,@phone,@message,@locale)");
        command.Parameters.AddWithValue("id", id); command.Parameters.AddWithValue("name", request.Name!); command.Parameters.AddWithValue("email", request.Email!);
        command.Parameters.AddWithValue("organization", request.Organization!); command.Parameters.AddWithValue("service", request.Service!);
        command.Parameters.AddWithValue("phone", request.Phone!); command.Parameters.AddWithValue("message", request.Message!); command.Parameters.AddWithValue("locale", request.Locale!);
        await command.ExecuteNonQueryAsync(ct); return id;
    }

    public async Task<List<InquiryResponse>> InquiriesAsync(int take, int offset, CancellationToken ct)
    {
        await using var command = source.CreateCommand("SELECT id,name,email,organization,service,phone,message,locale,status,created_at,notes FROM inquiries ORDER BY created_at DESC,id DESC LIMIT @take OFFSET @offset");
        command.Parameters.AddWithValue("take", take); command.Parameters.AddWithValue("offset", offset);
        await using var reader = await command.ExecuteReaderAsync(ct); var result = new List<InquiryResponse>();
        while (await reader.ReadAsync(ct)) result.Add(ReadInquiry(reader)); return result;
    }

    private static InquiryResponse ReadInquiry(NpgsqlDataReader r) => new(r.GetGuid(0),r.GetString(1),r.GetString(2),r.GetString(3),r.GetString(4),r.GetString(5),r.GetString(6),r.GetString(7),r.GetString(8),r.GetDateTime(9),r.GetString(10));

    public async Task<InquiryResponse?> PatchInquiryAsync(Guid id, string status, string notes, CancellationToken ct)
    {
        await using var command = source.CreateCommand("UPDATE inquiries SET status=@status,notes=@notes,updated_at=now() WHERE id=@id RETURNING id,name,email,organization,service,phone,message,locale,status,created_at,notes");
        command.Parameters.AddWithValue("id", id); command.Parameters.AddWithValue("status", status); command.Parameters.AddWithValue("notes", notes);
        await using var reader = await command.ExecuteReaderAsync(ct); return await reader.ReadAsync(ct) ? ReadInquiry(reader) : null;
    }

    public async Task<bool> DeleteInquiryAsync(Guid id, CancellationToken ct)
    {
        await using var command = source.CreateCommand("DELETE FROM inquiries WHERE id=@id"); command.Parameters.AddWithValue("id", id);
        return await command.ExecuteNonQueryAsync(ct) > 0;
    }

    public async Task<object> StatsAsync(CancellationToken ct)
    {
        await using var command = source.CreateCommand("SELECT (SELECT count(*) FROM inquiries),(SELECT count(*) FROM inquiries WHERE status='new'),published_version,draft_version FROM site_content WHERE id=1");
        await using var reader = await command.ExecuteReaderAsync(ct); if (!await reader.ReadAsync(ct)) throw new InvalidOperationException("Content not initialized.");
        return new { inquiries = reader.GetInt64(0), newInquiries = reader.GetInt64(1), publishedVersion = reader.GetInt64(2), draftVersion = reader.GetInt64(3) };
    }

    public async Task<Guid> SaveMediaAsync(string name, string contentType, byte[] bytes, Guid userId, CancellationToken ct)
    {
        var id = Guid.NewGuid(); await using var command = source.CreateCommand("INSERT INTO media(id,name,content_type,bytes,uploaded_by) VALUES(@id,@name,@type,@bytes,@user)");
        command.Parameters.AddWithValue("id", id); command.Parameters.AddWithValue("name", name); command.Parameters.AddWithValue("type", contentType);
        command.Parameters.AddWithValue("bytes", bytes); command.Parameters.AddWithValue("user", userId);
        await command.ExecuteNonQueryAsync(ct); return id;
    }

    public async Task<MediaFile?> GetMediaAsync(Guid id, CancellationToken ct)
    {
        await using var command = source.CreateCommand("SELECT name,content_type,bytes FROM media WHERE id=@id"); command.Parameters.AddWithValue("id", id);
        await using var reader = await command.ExecuteReaderAsync(ct);
        return await reader.ReadAsync(ct) ? new(id, reader.GetString(0), reader.GetString(1), reader.GetFieldValue<byte[]>(2)) : null;
    }
}
