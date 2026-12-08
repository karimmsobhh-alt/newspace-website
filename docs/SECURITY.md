# Security and operator responsibilities

The package supplies an authenticated CMS and database-backed inquiry service, not a security certification or a managed operating environment. Run production traffic through HTTPS, review the deployment configuration, and complete the privacy and content approvals before collecting real personal data.

## Administrator credentials and sessions

The first account requires explicit `ADMIN_EMAIL` and `ADMIN_PASSWORD` environment variables. No usable default administrator password is shipped. Passwords must contain 12–256 characters without control characters. Generate a long unique password with a password manager or `openssl rand -hex 24`, and store it in a protected operator secret store rather than the repository or frontend.

The implemented password format uses salted PBKDF2-HMAC-SHA256 with 600,000 iterations and per-password random salts. Authentication creates a random opaque bearer token with an eight-hour expiry; PostgreSQL stores its SHA-256 hash, not the raw token. Administrator operations require the bearer session on the API. There is no public account registration and no authentication cookie.

The browser holds the session in `sessionStorage`, with an in-memory fallback if storage is unavailable. This reduces persistence compared with local storage, but it does **not** make the token immune to script injection, browser extensions, a compromised computer, or sharing an authenticated tab. Never paste tokens into a public URL, frontend config, issue, chat, or log.

Successful logout revokes that session. An offline logout can clear browser state without reaching the server; the token then remains usable until expiry or server revocation. Password change requires the current password and revokes all sessions for that administrator. Use **Account security → Change your password** for normal rotation, then sign in again. Changing bootstrap `.env` values alone does not rotate an existing account.

## Recover a lost administrator password

The actual API implements `--reset-admin` as a one-off operator mode. It requires a valid database connection, the exact existing `ADMIN_EMAIL`, and a newly supplied `ADMIN_PASSWORD`; it applies necessary startup initialization, updates that account's password hash, revokes all of that account's sessions, and exits without starting an HTTP server. A non-matching administrator email is refused. Do not expose this operation as a public endpoint or invent an email-reset service: SMTP reset delivery is not implemented.

For Compose, schedule a maintenance window, back up the database, set the existing email and a new generated password in the protected `.env`, and run:

```bash
docker compose stop api
docker compose up -d postgres
docker compose run --rm --no-deps api --reset-admin
docker compose up -d api
```

Confirm that the one-off command reports completion and exits successfully before restarting normal traffic. Sign in with the new password and verify that old sessions fail. Protect or remove obsolete secret copies. The Compose configuration still requires explicit credential values when creating API containers, even after the account exists.

For a manual build, supply the database and credential environment variables in the current operator terminal and run from the repository root:

```bash
dotnet run --project backend/NewSpace.Api.csproj --no-launch-profile -- --reset-admin
```

For published output, run `dotnet NewSpace.Api.dll --reset-admin` in its published directory with the same protected environment. Stop the normal service while recovering access. Do not delete the database, seed a second accidental account, or modify password hashes by hand.

## Network boundaries, CORS, and HTTPS

The supplied Compose ports bind only to `127.0.0.1`: nginx on 8088 and the API on 8080. PostgreSQL has no host port. The API defaults to port 8080 in the deployment instructions, with `ASPNETCORE_URLS=http://0.0.0.0:8080` inside its container. Expose only an HTTPS edge proxy publicly; do not expose PostgreSQL or the Docker socket.

`AllowedOrigins__0` and subsequent entries must be exact approved browser origins. Production accepts HTTPS origins; HTTP loopback origins are allowed only when `ASPNETCORE_ENVIRONMENT=Development`. The local Compose template therefore uses Development. Set it to **Production** and use HTTPS origins before public deployment. Do not use wildcards, trailing slashes, or repository paths. For project Pages, the origin is `https://YOUR-ACCOUNT.github.io`, not its `/YOUR-REPOSITORY/` path.

CORS controls which browser origins can read API responses; it is not an access-control mechanism for non-browser clients. The public content, inquiry submission, and public media endpoints remain deliberately public. All administrator endpoints require server authentication, whether the administrator route is hidden or linked.

`TrustedProxies__0` and subsequent entries, if configured on the API, must be explicit trusted proxy IP addresses. With no configured proxies, forwarded headers are ignored. This protects client-IP attribution from arbitrary `X-Forwarded-For` headers, but proxied visitors can share the proxy's apparent address and therefore a rate-limit bucket. A production operator must configure the actual trusted hop and edge rate limiting deliberately. Container addresses may change on recreation; use an explicitly managed address/network or update configuration together with topology. Do not clear the trusted-proxy restrictions to make a forwarded-header test pass.

The API processes one trusted forwarding hop. A host HTTPS proxy followed by the supplied nginx container is a two-hop path: simply trusting nginx alone does not necessarily identify the original browser IP. Configure the edge and forwarding behavior for your topology and test client attribution, or enforce per-client limits at the edge. Do not claim the default Compose configuration already supplies accurate distributed client-IP limits.

Use your reverse proxy's validated HTTPS and certificate-renewal configuration. Add an appropriate HSTS policy at the edge after confirming HTTPS works for the intended site. The API enables HSTS outside Development, but TLS termination and trusted forwarding still need correct deployment configuration. Keep local HTTP and public HTTPS configuration separate.

## Implemented request and content safeguards

The API uses parameterized Npgsql SQL commands. Startup migration application runs under a PostgreSQL advisory transaction lock and records migration checksums; previously applied SQL must not be edited in place. Draft save and publication compare an expected version, preventing a silent stale-editor overwrite. Unpublished content is available only through authenticated administrator operations. The public content endpoint returns the published document.

CMS validation enforces the bilingual schema, corresponding structures and stable IDs, size/nesting limits, plain text rather than arbitrary HTML, and allowlisted URL forms. Accepted asset references are approved HTTPS URLs, `/assets/...`, and `/api/media/...`. Do not bypass these restrictions to embed scripts or publish unapproved external resources. Publication updates the database and does not require a frontend rebuild.

The API validates inquiry fields and service IDs, rejects its honeypot field when filled, and applies request-size limits. It includes fixed-window per-client rate controls for login/password operations, inquiry submissions, and media uploads, plus request/password-work concurrency limits. Limit rejection returns HTTP 429 and a retry indication. These are in-process controls; they reset on restart and do not coordinate across replicas. They are not a substitute for edge abuse protection, monitoring, or a denial-of-service defense.

Error responses avoid exposing PostgreSQL connection details or detailed database exception fields, and sensitive SQL parameter logging is disabled. Keep production debug output off. Do not enable request-body or authorization-header logging at a reverse proxy, analytics service, or troubleshooting middleware without a narrowly controlled and justified process.

The API sends restrictive response headers for its JSON responses and prevents MIME sniffing. The supplied static nginx also adds basic response headers. A frontend content-security policy must be tested against the real Angular bundle, fonts, media domains, and configured API origin before enforcement; do not claim the API's JSON policy secures an independently hosted Pages frontend. Keep packages and base images patched and review dependency upgrades rather than freezing vulnerable versions indefinitely.

## Public uploads and private data

Authenticated uploads accept signature-checked JPEG, PNG, WebP, and PDF files with matching extensions, up to 5 MB per file. Uploaded bytes and metadata live in PostgreSQL. PDF responses are downloads with a restrictive sandbox policy; arbitrary executable files and SVG are not accepted. Signature checking is not full malware scanning or a guarantee that a document is harmless. Review approved files before upload and add appropriate scanning controls if the operating risk requires them.

Media URLs are public without authentication and may be cached for a long period. An uploaded file becomes publicly reachable even if a draft referencing it is not published. Do not upload personal or confidential documents. Removing a link from content does not delete the file, revoke copies, or purge external caches. The package does not provide a private attachment vault or media-erasure guarantee.

Public seed files and public content JSON are downloadable, including settings that are hidden from visual display. Never put secrets or sensitive data in CMS settings, hidden credential/partner sections, bundled content, `config.json`, or frontend build variables. `API_URL` and `SITE_URL` are public routing/canonical settings, not a place for credentials.

Inquiries, internal notes, password hashes, and session hashes are private database records. The authenticated API has inquiry listing/updating and deletion operations; the dashboard's follow-up status does not send email. **No SMTP notifications, automatic inquiry email delivery, scheduled retention purge, or legally approved retention policy is implemented.** Assign an operator to monitor the dashboard and adopt real retention, deletion, privacy-request, and incident-handling procedures, including backups.

## Operating checklist

Keep `.env`, connection strings, private certificates, backups, and secret-manager exports out of Git and Docker build contexts. The root `.dockerignore` excludes local secrets and generated data, but the operator must also check repository history and other publishing paths. Restrict file permissions and host access; a user with Docker administration rights can inspect container environment secrets.

For remote PostgreSQL, follow the provider's verified TLS configuration and private-network controls. The app needs schema permissions for startup migrations, not unrelated database access. Back up the database with protected off-host storage and test restoring content, media, and inquiries. A restored backup may contain old session records; revoke them after recovery. `docker compose down -v` is destructive and is not a password-reset procedure.

Before launch, verify the owner-approved company credentials, relationship claims, contact details, privacy notice, and illustrative fictional hero described in [CMS-GUIDE.md](CMS-GUIDE.md). Inquiry submission is not marketing consent. Do not assert Saudi-only storage or blanket regulatory compliance without confirming the actual deployed processing and legal requirements.

Build CI is not a penetration test or completed production security audit. These instructions do not claim Docker, cloud, or IIS tests were executed. Record actual validation and operational acceptance separately. For a suspected exposure, restrict access, rotate affected secrets, revoke sessions, preserve minimal necessary evidence privately, and involve the responsible operator rather than publishing sensitive records in an issue.
