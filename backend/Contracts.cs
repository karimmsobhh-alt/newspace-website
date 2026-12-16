using System.Net.Mail;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace NewSpace.Api;

public sealed record LoginRequest(string? Email, string? Password);
public sealed record PasswordRequest(string? CurrentPassword, string? NewPassword);
public sealed record InquiryRequest(string? Name, string? Email, string? Organization, string? Service, string? Phone, string? Message, string? Locale, string? Website, string? TurnstileToken = null);
public sealed record InquiryPatch(string? Status, string? Notes);
public sealed record ContentUpdate(JsonElement Document, long ExpectedVersion);
public sealed record VersionRequest(long ExpectedVersion);
public sealed record ContentResponse(JsonElement Document, long Version, long PublishedVersion, DateTime UpdatedAt);
public sealed record RevisionResponse(Guid Id, long Version, DateTime PublishedAt);
public sealed record InquiryResponse(Guid Id, string Name, string Email, string Organization, string Service, string Phone, string Message, string Locale, string Status, DateTime CreatedAt, string Notes);
public sealed record AdminUser(Guid Id, string Email, string PasswordHash);
public sealed record SessionUser(Guid Id, string Email);
public sealed record MediaFile(Guid Id, string Name, string ContentType, byte[] Bytes);
public sealed class InputException(string message) : Exception(message);
public sealed class SetupException(string message) : Exception(message);

public static partial class Input
{
    public static readonly HashSet<string> Services = ["custom-software", "modernization", "quality-engineering", "specialist-teams", "ai-data", "not-sure"];
    public static readonly HashSet<string> Statuses = ["new", "contacted", "in-progress", "closed"];

    public static bool IsEmail(string? value)
    {
        if (string.IsNullOrWhiteSpace(value) || value.Length > 254 || value.Any(char.IsWhiteSpace)) return false;
        return MailAddress.TryCreate(value, out var address) && string.Equals(address.Address, value, StringComparison.OrdinalIgnoreCase)
            && address.Host.Contains('.') && !value.Contains('\r') && !value.Contains('\n');
    }

    public static string Text(string? value, string field, int min, int max, bool multiline = false)
    {
        var clean = (value ?? "").Trim();
        if (clean.Length < min || clean.Length > max || clean.Any(c => char.IsControl(c) && !(multiline && c is '\n' or '\r' or '\t')))
            throw new InputException($"{field} must contain {min}–{max} characters without control characters.");
        return clean;
    }

    public static InquiryRequest ValidateInquiry(InquiryRequest value)
    {
        var name = Text(value.Name, "name", 2, 120);
        var email = Text(value.Email, "email", 3, 254);
        if (!IsEmail(email)) throw new InputException("Enter a valid email address.");
        if (!Services.Contains(value.Service ?? "")) throw new InputException("Select a valid service.");
        if (value.Locale is not ("en" or "ar")) throw new InputException("locale must be en or ar.");
        return value with {
            Name = name, Email = email.ToLowerInvariant(),
            Organization = Text(value.Organization, "organization", 0, 180),
            Phone = Text(value.Phone, "phone", 0, 40),
            Message = Text(value.Message, "message", 0, 6000, true)
        };
    }

    public static void ValidatePassword(string? password)
    {
        if (password is null || password.Length < 12 || password.Length > 256 || password.Any(char.IsControl))
            throw new InputException("Password must contain 12–256 characters without control characters.");
    }

    public static bool SafeUrl(string value)
    {
        if (value.Length > 2048 || value.Any(char.IsWhiteSpace) || value.Contains('\\') || value.Contains('#')) return false;
        if (value.StartsWith("/assets/", StringComparison.Ordinal) || value.StartsWith("/api/media/", StringComparison.Ordinal))
        {
            var decoded = Uri.UnescapeDataString(value.Split('?')[0]);
            return !decoded.Contains("..", StringComparison.Ordinal) && !decoded.Contains('\\') && !decoded.Contains('\0') && !decoded.Contains("//", StringComparison.Ordinal);
        }
        return Uri.TryCreate(value, UriKind.Absolute, out var uri) && uri.Scheme == Uri.UriSchemeHttps && !string.IsNullOrEmpty(uri.Host) && string.IsNullOrEmpty(uri.UserInfo);
    }

    [GeneratedRegex("^[a-z0-9][a-z0-9-]{0,79}$", RegexOptions.CultureInvariant)]
    public static partial Regex IdPattern();
}

/// <summary>The packaged canonical seed defines complete nested CMS shapes, not editable field values.</summary>
public sealed class ContentValidator
{
    private JsonElement? _template;
    private static readonly string[] Sections = ["nav", "home", "services", "industries", "methodology", "engagements", "company", "contact", "privacy", "careers", "footer"];
    private static readonly string[] SettingsText = ["companyName", "logoUrl", "heroImageUrl", "profileUrl", "email", "pmoEmail", "careersEmail", "phone", "mobile", "cr", "unifiedNumber", "vat", "licenseNumber"];

    public void SetTemplate(JsonElement document)
    {
        Validate(document);
        _template = document.Clone();
    }

    public void Validate(JsonElement document)
    {
        if (document.ValueKind != JsonValueKind.Object || document.GetRawText().Length > 1_000_000) Fail("document must be an object under 1 MB.");
        RequireKeys(document, ["schemaVersion", "settings", "locales"], "document");
        var schemaVersion = document.GetProperty("schemaVersion");
        if (schemaVersion.ValueKind != JsonValueKind.Number || !schemaVersion.TryGetInt32(out var version) || version != 1) Fail("schemaVersion must be 1.");
        var settings = document.GetProperty("settings");
        if (settings.ValueKind != JsonValueKind.Object) Fail("settings must be an object.");
        RequireKeys(settings, [..SettingsText, "showCredentials", "showEcosystem", "ecosystem", "address"], "settings");
        foreach (var field in SettingsText)
        {
            var node = settings.GetProperty(field);
            if (node.ValueKind != JsonValueKind.String) Fail($"settings.{field} must be text.");
            var value = node.GetString()!;
            var max = field.EndsWith("Url", StringComparison.Ordinal) ? 2048 : 254;
            if (value.Length > max || value.Any(char.IsControl) || value.Contains('<') || value.Contains('>')) Fail($"settings.{field} is invalid.");
            if (field == "companyName" && string.IsNullOrWhiteSpace(value)) Fail("companyName is required.");
            if (field.EndsWith("Url", StringComparison.Ordinal) && value.Length > 0 && !Input.SafeUrl(value)) Fail($"settings.{field} requires HTTPS, /assets/ or /api/media/.");
            if (field.EndsWith("Email", StringComparison.OrdinalIgnoreCase) && !Input.IsEmail(value)) Fail($"settings.{field} requires a valid email.");
        }
        foreach (var field in new[] { "showCredentials", "showEcosystem" })
            if (settings.GetProperty(field).ValueKind is not (JsonValueKind.True or JsonValueKind.False)) Fail($"settings.{field} must be boolean.");
        var ecosystem = settings.GetProperty("ecosystem");
        if (ecosystem.ValueKind != JsonValueKind.Array || ecosystem.GetArrayLength() > 100) Fail("ecosystem must be an array of at most 100 strings.");
        foreach (var item in ecosystem.EnumerateArray()) ValidateString(item, "settings.ecosystem", 200, false);
        var address = settings.GetProperty("address");
        RequireKeys(address, ["en", "ar"], "settings.address");
        ValidateString(address.GetProperty("en"), "settings.address.en", 1000, false);
        ValidateString(address.GetProperty("ar"), "settings.address.ar", 1000, false);
        var locales = document.GetProperty("locales");
        RequireKeys(locales, ["en", "ar"], "locales");
        foreach (var language in new[] { "en", "ar" })
        {
            var locale = locales.GetProperty(language);
            RequireKeys(locale, Sections, $"locales.{language}");
            foreach (var field in Sections)
            {
                var section = locale.GetProperty(field);
                if (section.ValueKind is not (JsonValueKind.Object or JsonValueKind.Array)) Fail($"locales.{language}.{field} must be a structured section.");
                var count = 0;
                Walk(section, $"locales.{language}.{field}", 0, ref count);
                if (_template is { } template)
                    Shape(section, template.GetProperty("locales").GetProperty(language).GetProperty(field), $"locales.{language}.{field}");
            }
        }
        Bilingual(locales.GetProperty("en"), locales.GetProperty("ar"), "locales");
    }

    private static void RequireKeys(JsonElement value, IEnumerable<string> keys, string path)
    {
        if (value.ValueKind != JsonValueKind.Object) Fail($"{path} must be an object.");
        var expected = keys.ToHashSet(StringComparer.Ordinal);
        var seen = new HashSet<string>(StringComparer.Ordinal);
        foreach (var property in value.EnumerateObject())
            if (!seen.Add(property.Name) || !expected.Contains(property.Name)) Fail($"{path}: duplicate or unknown field {property.Name}.");
        foreach (var key in expected) if (!value.TryGetProperty(key, out _)) Fail($"{path}.{key} is required.");
    }

    private static void ValidateString(JsonElement value, string path, int max, bool allowEmpty)
    {
        if (value.ValueKind != JsonValueKind.String) Fail($"{path} must be text.");
        var text = value.GetString()!;
        if (text.Length > max || (!allowEmpty && string.IsNullOrWhiteSpace(text)) || text.Contains('<') || text.Contains('>') || text.Any(c => char.IsControl(c) && c is not ('\r' or '\n' or '\t')))
            Fail($"{path} must be plain text of at most {max} characters, not HTML.");
        var key = path.Split('.').Last();
        if (key == "id" && !Input.IdPattern().IsMatch(text)) Fail($"{path} must be a stable lowercase identifier.");
        if ((key.EndsWith("Url", StringComparison.OrdinalIgnoreCase) || key is "src") && text.Length > 0 && !Input.SafeUrl(text)) Fail($"{path} contains an unsafe URL.");
        if (text.TrimStart().StartsWith("javascript:", StringComparison.OrdinalIgnoreCase) || text.TrimStart().StartsWith("data:", StringComparison.OrdinalIgnoreCase)) Fail($"{path} contains an unsafe scheme.");
    }

    private static void Walk(JsonElement value, string path, int depth, ref int count)
    {
        if (depth > 12 || ++count > 12000) Fail("Content nesting or size exceeds the limit.");
        switch (value.ValueKind)
        {
            case JsonValueKind.String: ValidateString(value, path, 12000, false); break;
            case JsonValueKind.Object:
                var seen = new HashSet<string>(StringComparer.Ordinal);
                if (!value.EnumerateObject().Any()) Fail($"{path} must not be empty.");
                foreach (var property in value.EnumerateObject())
                {
                    if (!seen.Add(property.Name) || property.Name.Length > 80) Fail($"{path} contains duplicate or invalid keys.");
                    Walk(property.Value, path + "." + property.Name, depth + 1, ref count);
                }
                break;
            case JsonValueKind.Array:
                if (value.GetArrayLength() > 100) Fail($"{path} exceeds 100 items.");
                var ids = new HashSet<string>(StringComparer.Ordinal);
                foreach (var item in value.EnumerateArray())
                {
                    if (item.ValueKind == JsonValueKind.Object && item.TryGetProperty("id", out var id) && id.ValueKind == JsonValueKind.String && !ids.Add(id.GetString()!)) Fail($"{path} has duplicate ids.");
                    Walk(item, path, depth + 1, ref count);
                }
                break;
            case JsonValueKind.True: case JsonValueKind.False: break;
            case JsonValueKind.Number:
                if (!value.TryGetDouble(out var number) || !double.IsFinite(number) || Math.Abs(number) > 1_000_000) Fail($"{path} has an invalid number.");
                break;
            default: Fail($"{path} cannot be null."); break;
        }
    }

    private static void Shape(JsonElement value, JsonElement template, string path)
    {
        if (value.ValueKind != template.ValueKind && !(value.ValueKind is JsonValueKind.True or JsonValueKind.False && template.ValueKind is JsonValueKind.True or JsonValueKind.False)) Fail($"{path} has an incorrect type.");
        if (template.ValueKind == JsonValueKind.Object)
        {
            RequireKeys(value, template.EnumerateObject().Select(p => p.Name), path);
            foreach (var property in template.EnumerateObject()) Shape(value.GetProperty(property.Name), property.Value, path + "." + property.Name);
        }
        else if (template.ValueKind == JsonValueKind.Array && template.GetArrayLength() > 0)
        {
            if (value.GetArrayLength() == 0) Fail($"{path} requires at least one item.");
            foreach (var item in value.EnumerateArray()) Shape(item, template[0], path);
        }
    }

    private static void Bilingual(JsonElement en, JsonElement ar, string path)
    {
        if (en.ValueKind != ar.ValueKind && !(en.ValueKind is JsonValueKind.True or JsonValueKind.False && ar.ValueKind is JsonValueKind.True or JsonValueKind.False)) Fail($"{path} requires equivalent English/Arabic structures.");
        if (en.ValueKind == JsonValueKind.Object)
        {
            RequireKeys(ar, en.EnumerateObject().Select(p => p.Name), path + ".ar");
            foreach (var property in en.EnumerateObject())
            {
                if (property.Name == "id" && property.Value.GetRawText() != ar.GetProperty("id").GetRawText()) Fail($"{path} requires matching bilingual ids.");
                Bilingual(property.Value, ar.GetProperty(property.Name), path + "." + property.Name);
            }
        }
        else if (en.ValueKind == JsonValueKind.Array)
        {
            if (en.GetArrayLength() != ar.GetArrayLength()) Fail($"{path} requires equivalent bilingual arrays.");
            for (var i = 0; i < en.GetArrayLength(); i++) Bilingual(en[i], ar[i], path + $"[{i}]");
        }
    }

    private static void Fail(string message) => throw new InputException(message);
}
