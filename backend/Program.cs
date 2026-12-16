using System.Globalization;
using System.Net;
using System.Security.Claims;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Threading.RateLimiting;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Http.Features;
using Microsoft.AspNetCore.HttpOverrides;
using Microsoft.AspNetCore.RateLimiting;
using NewSpace.Api;
using Npgsql;

var resetAdmin = args.Contains("--reset-admin", StringComparer.Ordinal);
// This operational flag is handled before the ASP.NET configuration parser.
var builder = WebApplication.CreateBuilder(args.Where(a => a != "--reset-admin").ToArray());
var connectionString = builder.Configuration.GetConnectionString("Database");
if (string.IsNullOrWhiteSpace(connectionString))
{
    Console.Error.WriteLine("Setup failed: supply ConnectionStrings__Database with a PostgreSQL connection string.");
    return 1;
}
NpgsqlDataSource dataSource;
try
{
    var connection = new NpgsqlConnectionStringBuilder(connectionString);
    if (string.IsNullOrWhiteSpace(connection.Host) || string.IsNullOrWhiteSpace(connection.Database)) throw new ArgumentException();
    if (!connection.ContainsKey("Maximum Pool Size")) connection.MaxPoolSize = 30;
    if (!connection.ContainsKey("Timeout")) connection.Timeout = 10;
    if (!connection.ContainsKey("Command Timeout")) connection.CommandTimeout = 15;
    // Never enable sensitive parameter values or detailed PostgreSQL exception fields.
    connection.IncludeErrorDetail = false; connection.LogParameters = false;
    dataSource = new NpgsqlDataSourceBuilder(connection.ConnectionString).Build();
}
catch (Exception e) when (e is ArgumentException or InvalidOperationException)
{
    Console.Error.WriteLine("Setup failed: ConnectionStrings__Database is not a valid PostgreSQL connection string.");
    return 1;
}
await using var ownedDataSource = dataSource;

if (string.IsNullOrWhiteSpace(builder.Configuration["ASPNETCORE_URLS"]) && string.IsNullOrWhiteSpace(builder.Configuration["urls"]) && int.TryParse(Environment.GetEnvironmentVariable("PORT"), out var port) && port is > 0 and <= 65535)
    builder.WebHost.UseUrls($"http://0.0.0.0:{port}");
builder.WebHost.ConfigureKestrel(options => {
    options.AddServerHeader = false;
    options.Limits.MaxRequestBodySize = 6 * 1024 * 1024;
    options.Limits.MaxRequestHeadersTotalSize = 16 * 1024;
    options.Limits.RequestHeadersTimeout = TimeSpan.FromSeconds(15);
    options.Limits.KeepAliveTimeout = TimeSpan.FromSeconds(60);
});
builder.Services.Configure<FormOptions>(options => {
    options.MultipartBodyLengthLimit = 5 * 1024 * 1024;
    options.ValueLengthLimit = 1024;
    options.ValueCountLimit = 4;
    options.MultipartHeadersLengthLimit = 4096;
    options.MultipartBoundaryLengthLimit = 128;
});
builder.Services.Configure<RouteHandlerOptions>(options => options.ThrowOnBadRequest = true);
builder.Services.ConfigureHttpJsonOptions(options => {
    options.SerializerOptions.PropertyNamingPolicy = JsonNamingPolicy.CamelCase;
    options.SerializerOptions.MaxDepth = 32;
    options.SerializerOptions.UnmappedMemberHandling = JsonUnmappedMemberHandling.Disallow;
});
var origins = builder.Configuration.GetSection("AllowedOrigins").Get<string[]>() ?? [];
if (origins.Length == 0 && builder.Environment.IsDevelopment()) origins = ["http://localhost:4200", "http://127.0.0.1:4200", "http://localhost:5173", "http://localhost:3000"];
if (origins.Any(origin => !Uri.TryCreate(origin, UriKind.Absolute, out var uri) || origin != uri.GetLeftPart(UriPartial.Authority) || !string.IsNullOrEmpty(uri.UserInfo) || uri.Host.Contains('*') || (uri.Scheme != "https" && !(builder.Environment.IsDevelopment() && uri.Scheme == "http" && uri.IsLoopback))))
{
    Console.Error.WriteLine("Setup failed: AllowedOrigins must contain exact HTTPS origins without paths/wildcards. HTTP loopback origins are allowed only in Development.");
    return 1;
}
builder.Services.AddCors(options => options.AddDefaultPolicy(policy => {
    if (origins.Length > 0) policy.WithOrigins(origins);
    policy.WithMethods("GET", "POST", "PUT", "PATCH", "DELETE", "OPTIONS").WithHeaders("Content-Type", "Authorization").WithExposedHeaders("Retry-After");
}));
var proxies = builder.Configuration.GetSection("TrustedProxies").Get<string[]>() ?? [];
if (proxies.Any(proxy => !IPAddress.TryParse(proxy, out _)))
{
    Console.Error.WriteLine("Setup failed: TrustedProxies entries must be explicit proxy IP addresses.");
    return 1;
}
builder.Services.Configure<ForwardedHeadersOptions>(options => {
    options.ForwardedHeaders = ForwardedHeaders.XForwardedFor | ForwardedHeaders.XForwardedProto;
    options.ForwardLimit = 1;
    options.KnownIPNetworks.Clear(); options.KnownProxies.Clear();
    foreach (var proxy in proxies) options.KnownProxies.Add(IPAddress.Parse(proxy));
});
builder.Services.AddSingleton(dataSource);
builder.Services.AddSingleton<Database>();
builder.Services.AddSingleton<PasswordService>();
builder.Services.AddSingleton<ContentValidator>();
var mailOptions = builder.Configuration.GetSection("Mail").Get<MailOptions>() ?? new MailOptions();
if (mailOptions.Enabled && (!Input.IsEmail(mailOptions.FromAddress) || !Input.IsEmail(mailOptions.NotifyTo) || mailOptions.NotifyCc.Any(cc => !string.IsNullOrWhiteSpace(cc) && !Input.IsEmail(cc)) || mailOptions.Port is < 1 or > 65535))
{
    Console.Error.WriteLine("Setup failed: Mail__FromAddress, Mail__NotifyTo and Mail__NotifyCc must be valid email addresses and Mail__Port a valid port.");
    return 1;
}
builder.Services.AddSingleton(mailOptions);
builder.Services.AddSingleton<InquiryMailer>();
builder.Services.AddHostedService(services => services.GetRequiredService<InquiryMailer>());
builder.Services.AddSingleton(builder.Configuration.GetSection("Turnstile").Get<TurnstileOptions>() ?? new TurnstileOptions());
builder.Services.AddHttpClient<TurnstileVerifier>(client => client.Timeout = TimeSpan.FromSeconds(10));
builder.Services.AddAuthentication(SessionAuthenticationHandler.SchemeName).AddScheme<AuthenticationSchemeOptions, SessionAuthenticationHandler>(SessionAuthenticationHandler.SchemeName, _ => { });
builder.Services.AddAuthorization();
builder.Services.AddRateLimiter(options => {
    options.GlobalLimiter = PartitionedRateLimiter.Create<HttpContext, string>(context => {
        var expensive = context.Request.Path == "/api/auth/login" || context.Request.Path == "/api/auth/password";
        return RateLimitPartition.GetConcurrencyLimiter(expensive ? "password-work" : "requests", _ => new ConcurrencyLimiterOptions { PermitLimit = expensive ? 4 : 100, QueueLimit = 0 });
    });
    options.AddPolicy("login", context => RateLimitPartition.GetFixedWindowLimiter(ClientIp(context), _ => new FixedWindowRateLimiterOptions { PermitLimit = 10, Window = TimeSpan.FromMinutes(10), QueueLimit = 0, AutoReplenishment = true }));
    options.AddPolicy("inquiry", context => RateLimitPartition.GetFixedWindowLimiter(ClientIp(context), _ => new FixedWindowRateLimiterOptions { PermitLimit = 5, Window = TimeSpan.FromMinutes(1), QueueLimit = 0, AutoReplenishment = true }));
    options.AddPolicy("media", context => RateLimitPartition.GetFixedWindowLimiter(ClientIp(context), _ => new FixedWindowRateLimiterOptions { PermitLimit = 20, Window = TimeSpan.FromMinutes(1), QueueLimit = 0, AutoReplenishment = true }));
    options.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
    options.OnRejected = async (context, ct) => {
        var retry = context.Lease.TryGetMetadata(MetadataName.RetryAfter, out var after) ? Math.Max(1, (int)Math.Ceiling(after.TotalSeconds)) : 60;
        context.HttpContext.Response.StatusCode = 429;
        context.HttpContext.Response.Headers.RetryAfter = retry.ToString(CultureInfo.InvariantCulture);
        await context.HttpContext.Response.WriteAsJsonAsync(new { message = "Too many requests. Please try again later." }, ct);
    };
});

var app = builder.Build();
try
{
    using var startupTimeout = new CancellationTokenSource(TimeSpan.FromMinutes(2));
    await app.Services.GetRequiredService<Database>().InitializeAsync(AppContext.BaseDirectory,
        Environment.GetEnvironmentVariable("ADMIN_EMAIL"), Environment.GetEnvironmentVariable("ADMIN_PASSWORD"), resetAdmin,
        app.Services.GetRequiredService<ContentValidator>(), app.Services.GetRequiredService<PasswordService>(), startupTimeout.Token);
}
catch (SetupException e) { Console.Error.WriteLine("Setup failed: " + e.Message); return 1; }
catch (Exception e) when (e is NpgsqlException or TimeoutException or OperationCanceledException)
{
    Console.Error.WriteLine("Setup failed: PostgreSQL initialization could not complete. Check database availability, permissions, credentials and migration locks. No connection details are logged.");
    return 1;
}
if (resetAdmin)
{
    Console.WriteLine("Administrator password reset completed; all of this administrator's sessions were revoked. No HTTP server was started.");
    return 0;
}

app.Use(async (context, next) => {
    context.Response.Headers.XContentTypeOptions = "nosniff";
    context.Response.Headers["Referrer-Policy"] = "strict-origin-when-cross-origin";
    context.Response.Headers["Permissions-Policy"] = "camera=(), microphone=(), geolocation=()";
    context.Response.Headers.ContentSecurityPolicy = "default-src 'none'; base-uri 'none'; form-action 'none'";
    context.Response.Headers["Cross-Origin-Resource-Policy"] = "cross-origin";
    context.Response.Headers.CacheControl = "no-store";
    var size = context.Features.Get<IHttpMaxRequestBodySizeFeature>();
    var maximum = context.Request.Path == "/api/admin/media" ? 5 * 1024 * 1024 + 65536 : 1024 * 1024;
    if (size is { IsReadOnly: false }) size.MaxRequestBodySize = maximum;
    if (context.Request.ContentLength > maximum)
    { context.Response.StatusCode = 413; await context.Response.WriteAsJsonAsync(new { message = "Request body exceeds the permitted size." }); return; }
    try { await next(context); }
    catch (OperationCanceledException) when (context.RequestAborted.IsCancellationRequested) { }
    catch (Exception e)
    {
        if (context.Response.HasStarted) { context.Abort(); return; }
        var code = e switch { InputException => 400, BadHttpRequestException bad => bad.StatusCode, JsonException => 400, InvalidDataException => 400, NpgsqlException => 503, TimeoutException => 503, _ => 500 };
        if (code >= 500) app.Logger.LogError("Request failed ({ErrorType}); trace {TraceId}.", e.GetType().Name, context.TraceIdentifier);
        context.Response.StatusCode = code;
        await context.Response.WriteAsJsonAsync(new { message = e is InputException ? e.Message : code switch { 400 => "Invalid request body.", 413 => "Request body exceeds the permitted size.", 503 => "Service temporarily unavailable. Please try again later.", _ => "Unable to complete the request." }, traceId = context.TraceIdentifier });
    }
});
// Untrusted X-Forwarded-* headers are ignored unless the operator explicitly supplies proxy IPs.
if (proxies.Length > 0) app.UseForwardedHeaders();
if (!app.Environment.IsDevelopment()) app.UseHsts();
app.UseCors();
app.UseRateLimiter();
app.UseAuthentication();
app.UseAuthorization();

app.MapGet("/api/health", async (Database db, CancellationToken ct) => await db.IsReadyAsync(ct) ? Results.Ok(new { status = "ready" }) : Results.Json(new { status = "unavailable" }, statusCode: 503));
app.MapGet("/api/content", async (Database db, CancellationToken ct) => Results.Json(await db.PublicContentAsync(ct)));
app.MapPost("/api/inquiries", async (InquiryRequest request, HttpContext context, Database db, InquiryMailer mailer, TurnstileVerifier turnstile, CancellationToken ct) => {
    if (!string.IsNullOrEmpty(request.Website)) return Results.BadRequest(new { message = "Unable to accept this submission." });
    var valid = Input.ValidateInquiry(request);
    var arabic = request.Locale == "ar";
    switch (await turnstile.VerifyAsync(request.TurnstileToken, context.Connection.RemoteIpAddress?.ToString(), ct))
    {
        case TurnstileResult.Rejected:
            return Results.BadRequest(new { message = arabic ? "تعذّر التحقق من أنك لست روبوتًا. أعد المحاولة." : "Verification failed. Please complete the security check and try again." });
        case TurnstileResult.Unavailable:
            return Results.Json(new { message = arabic ? "خدمة التحقق غير متاحة حاليًا. حاول مرة أخرى بعد قليل." : "Verification is temporarily unavailable. Please try again shortly." }, statusCode: 503);
    }
    var id = await db.CreateInquiryAsync(valid, ct);
    mailer.Enqueue(new InquiryMail(id, valid, DateTime.UtcNow));
    return Results.Json(new { id, message = arabic ? "تم استلام رسالتك. سيتواصل معك فريقنا قريبًا." : "Your inquiry has been received. Our team will contact you soon." }, statusCode: 201);
}).RequireRateLimiting("inquiry");
app.MapPost("/api/auth/login", async (LoginRequest request, Database db, PasswordService passwords, CancellationToken ct) => {
    if (!Input.IsEmail(request.Email) || request.Password is null || request.Password.Length > 256 || request.Password.Length == 0) return Results.BadRequest(new { message = "Enter a valid email and password." });
    var session = await db.LoginAsync(request.Email!.ToLowerInvariant(), request.Password, passwords, ct);
    if (session is null) return Results.Json(new { message = "Invalid email or password." }, statusCode: 401);
    return Results.Ok(new { token = session.Value.Token, expiresAt = session.Value.ExpiresAt, user = new { email = session.Value.Email } });
}).RequireRateLimiting("login");
var auth = app.MapGroup("/api/auth").RequireAuthorization();
auth.MapGet("/me", (ClaimsPrincipal user) => Results.Ok(new { email = user.FindFirstValue(ClaimTypes.Email) }));
auth.MapPost("/logout", async (ClaimsPrincipal user, Database db, CancellationToken ct) => {
    await db.LogoutAsync(Convert.FromHexString(user.FindFirstValue("session_hash")!), ct);
    return Results.Ok(new { message = "Signed out." });
});
auth.MapPost("/password", async (PasswordRequest request, ClaimsPrincipal user, Database db, PasswordService passwords, CancellationToken ct) => {
    Input.ValidatePassword(request.NewPassword);
    if (string.IsNullOrEmpty(request.CurrentPassword) || request.CurrentPassword.Length > 256) throw new InputException("currentPassword is required and must not exceed 256 characters.");
    if (request.CurrentPassword == request.NewPassword) throw new InputException("Choose a different password.");
    if (!await db.ChangePasswordAsync(UserId(user), request.CurrentPassword, request.NewPassword!, passwords, ct)) return Results.Json(new { message = "Current password is incorrect." }, statusCode: 400);
    return Results.Ok(new { message = "Password changed. All sessions have been revoked; sign in again." });
}).RequireRateLimiting("login");
var admin = app.MapGroup("/api/admin").RequireAuthorization();
admin.MapGet("/content", async (Database db, CancellationToken ct) => Results.Ok(await db.ContentAsync(ct)));
admin.MapPut("/content", async (ContentUpdate request, ContentValidator validator, Database db, CancellationToken ct) => {
    if (request.ExpectedVersion < 1) throw new InputException("expectedVersion must be a positive integer.");
    validator.Validate(request.Document);
    var content = await db.SaveContentAsync(request.Document, request.ExpectedVersion, ct);
    return content is null ? Conflict() : Results.Ok(content);
});
admin.MapPost("/content/publish", async (VersionRequest request, ClaimsPrincipal user, Database db, CancellationToken ct) => {
    if (request.ExpectedVersion < 1) throw new InputException("expectedVersion must be a positive integer.");
    var content = await db.PublishAsync(request.ExpectedVersion, UserId(user), ct);
    return content is null ? Conflict() : Results.Ok(content);
});
admin.MapGet("/revisions", async (int? take, int? offset, Database db, CancellationToken ct) => {
    var page = Pagination(take, offset); return Results.Ok(await db.RevisionsAsync(page.Take, page.Offset, ct));
});
admin.MapPost("/revisions/{id:guid}/restore", async (Guid id, VersionRequest request, Database db, CancellationToken ct) => {
    if (request.ExpectedVersion < 1) throw new InputException("expectedVersion must be a positive integer.");
    var content = await db.RestoreAsync(id, request.ExpectedVersion, ct);
    return content is null ? Results.Conflict(new { message = "Revision not found or draft changed. Refresh before restoring." }) : Results.Ok(content);
});
admin.MapGet("/inquiries", async (int? take, int? offset, Database db, CancellationToken ct) => {
    var page = Pagination(take, offset); return Results.Ok(await db.InquiriesAsync(page.Take, page.Offset, ct));
});
admin.MapPatch("/inquiries/{id:guid}", async (Guid id, InquiryPatch request, Database db, CancellationToken ct) => {
    if (!Input.Statuses.Contains(request.Status ?? "")) throw new InputException("status must be new, contacted, in-progress or closed.");
    var notes = Input.Text(request.Notes, "notes", 0, 10000, true);
    var result = await db.PatchInquiryAsync(id, request.Status!, notes, ct);
    return result is null ? Results.NotFound(new { message = "Inquiry not found." }) : Results.Ok(result);
});
admin.MapDelete("/inquiries/{id:guid}", async (Guid id, Database db, CancellationToken ct) => await db.DeleteInquiryAsync(id, ct) ? Results.NoContent() : Results.NotFound(new { message = "Inquiry not found." }));
admin.MapGet("/stats", async (Database db, CancellationToken ct) => Results.Ok(await db.StatsAsync(ct)));
admin.MapPost("/media", async (HttpRequest request, ClaimsPrincipal user, Database db, CancellationToken ct) => {
    if (request.ContentType is null || !request.ContentType.StartsWith("multipart/form-data", StringComparison.OrdinalIgnoreCase)) throw new InputException("Submit multipart/form-data with one file field named file.");
    var form = await request.ReadFormAsync(ct);
    if (form.Files.Count != 1 || form.Files[0].Name != "file" || form.Count > 0) throw new InputException("Exactly one file field named file is required.");
    var file = form.Files[0];
    if (file.Length is < 1 or > 5 * 1024 * 1024) return Results.Json(new { message = "File must be between 1 byte and 5 MB." }, statusCode: 413);
    var name = Path.GetFileName(file.FileName.Replace('\\', '/'));
    name = Input.Text(name, "filename", 1, 180);
    if (name.Contains('"') || name.Contains('<') || name.Contains('>')) throw new InputException("Invalid filename.");
    using var stream = new MemoryStream(); await file.CopyToAsync(stream, ct); var bytes = stream.ToArray();
    if (bytes.Length > 5 * 1024 * 1024) return Results.Json(new { message = "File exceeds 5 MB." }, statusCode: 413);
    var type = MediaValidation.Detect(bytes, Path.GetExtension(name).ToLowerInvariant());
    if (type is null) throw new InputException("Only signature-verified JPEG, PNG, WebP and PDF files with matching extensions are accepted.");
    var id = await db.SaveMediaAsync(name, type, bytes, UserId(user), ct);
    return Results.Json(new { url = $"/api/media/{id}", name }, statusCode: 201);
}).RequireRateLimiting("media");
app.MapGet("/api/media/{id:guid}", async (Guid id, HttpContext context, Database db, CancellationToken ct) => {
    var media = await db.GetMediaAsync(id, ct);
    if (media is null) return Results.NotFound(new { message = "File not found." });
    context.Response.Headers.CacheControl = "public, max-age=31536000, immutable";
    if (media.ContentType == "application/pdf") context.Response.Headers.ContentSecurityPolicy = "sandbox; default-src 'none'";
    return Results.File(media.Bytes, media.ContentType, fileDownloadName: media.ContentType == "application/pdf" ? media.Name : null, enableRangeProcessing: true);
});
app.MapFallback(() => Results.NotFound(new { message = "Endpoint not found." }));
await app.RunAsync();
return 0;

static string ClientIp(HttpContext context) => context.Connection.RemoteIpAddress?.MapToIPv6().ToString() ?? "unknown";
static Guid UserId(ClaimsPrincipal user) => Guid.Parse(user.FindFirstValue(ClaimTypes.NameIdentifier)!);
static IResult Conflict() => Results.Conflict(new { message = "Draft changed since it was loaded. Refresh and merge your changes." });
static (int Take, int Offset) Pagination(int? take, int? offset)
{
    if ((take ?? 50) is < 1 or > 100 || (offset ?? 0) is < 0 or > 100000) throw new InputException("take must be 1–100 and offset 0–100000.");
    return (take ?? 50, offset ?? 0);
}
