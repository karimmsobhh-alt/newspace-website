# New Space API

Portable ASP.NET Core **.NET 10** API using **Npgsql 10 / PostgreSQL**. No Manus services, framework-specific authentication provider, cookies, public signup, filesystem CMS persistence or hardcoded administrator account are required. The frontend and PostgreSQL are independently hosted. GitHub Pages can host the frontend, **not** this API or database.

## Build and verify

Run commands from the repository root, with .NET SDK 10 installed. In the supplied workspace the SDK is `/home/ubuntu/.dotnet/dotnet`; substitute that for `dotnet` if it is not on `PATH`.

```bash
dotnet restore backend/NewSpace.Api.csproj --locked-mode
dotnet build backend/NewSpace.Api.csproj -c Release --no-restore
dotnet publish backend/NewSpace.Api.csproj -c Release --no-restore -o ./artifacts/api

# Offline tests: no HTTP server or database is started.
dotnet restore backend/verification/NewSpace.Api.ContractTests.csproj --locked-mode
dotnet run --project backend/verification/NewSpace.Api.ContractTests.csproj \
  -c Release --no-restore -- "$PWD/content/seed.json"
```

`packages.lock.json` is committed for reproducible restore. The project copies `../content/seed.json` as `seed.json`, and `../database/migrations/*.sql` into `Migrations/`, in build and publish output. Compilation does not require the seed file to exist, but initial database setup does. The initial published document is version 1. Existing content is never overwritten by a changed packaged seed.

## Configuration and first startup

Create a PostgreSQL database and an application role able to create the schema and run migrations. PostgreSQL 16 or later is recommended. Neither application build nor the offline tests installs or starts PostgreSQL. Provide configuration through environment variables or a deployment secret manager:

| Variable | Purpose |
|---|---|
| `ConnectionStrings__Database` | Standard Npgsql connection string; required. |
| `ADMIN_EMAIL` | Explicit initial/reset administrator email. Required only when no users exist or when resetting. |
| `ADMIN_PASSWORD` | Explicit initial/reset password, 12–256 characters. No fallback or default exists. |
| `ASPNETCORE_URLS` | Listening URLs, e.g. `http://0.0.0.0:8080`. Takes priority over `PORT`. |
| `PORT` | Optional integer port; binds HTTP on `0.0.0.0` if no URL override is supplied. |
| `ASPNETCORE_ENVIRONMENT` | Use `Production` in deployment; `Development` for local HTTP origins. |
| `AllowedOrigins__0`, `AllowedOrigins__1`, … | Exact frontend origins, without trailing slash, paths or wildcards. Production requires HTTPS origins. |
| `TrustedProxies__0`, … | Optional explicit IP addresses of trusted immediate reverse proxies. |
| `AllowedHosts` | Optionally restrict request Host values (semicolon-separated ASP.NET host names). |

Illustrative local setup (prompts avoid shipping or storing default secrets):

```bash
read -r -s -p 'PostgreSQL application password: ' PG_PASSWORD; printf '\n'
export ConnectionStrings__Database="Host=127.0.0.1;Port=5432;Database=newspace;Username=newspace;Password=${PG_PASSWORD};SSL Mode=Prefer"
unset PG_PASSWORD
read -r -p 'Initial administrator email: ' ADMIN_EMAIL
read -r -s -p 'Initial administrator password (12+ characters): ' ADMIN_PASSWORD; printf '\n'
export ADMIN_EMAIL ADMIN_PASSWORD
export ASPNETCORE_ENVIRONMENT=Development
export ASPNETCORE_URLS=http://127.0.0.1:5080
export AllowedOrigins__0=http://localhost:4200
dotnet run --project backend/NewSpace.Api.csproj -c Release --no-build
```

The database in this example must already exist. Environment values remain in the process environment: use a secret manager in production, do not commit `.env` files, and remove initial admin variables from future normal starts after initialization. Existing accounts are not changed when bootstrap variables are supplied during a normal restart.

A production connection should verify the database server certificate, for example `SSL Mode=VerifyFull;Root Certificate=/run/secrets/postgres-ca.pem`. Configure the correct hostname, role, credentials and certificate for your provider; never expose PostgreSQL publicly unnecessarily. Database failures and configuration errors are sanitized: stack traces, DSNs, SQL parameters and credentials are not returned to clients.

Startup takes a PostgreSQL advisory transaction lock, applies checksum-tracked SQL migrations, creates the initial administrator only if no users exist, and seeds the site only if it is missing. These operations commit together; an incomplete first setup rolls back and exits nonzero with a clear error. Later instances share the lock and do not destructively reseed. Applied migrations must remain immutable. Add new numbered SQL files for changes; see `database/README.md`.

## Container / independent hosting

The Docker build context is the **repository root**:

```bash
docker build -f backend/Dockerfile -t newspace-api .
# Supply these values through your host's secret/configuration manager.
docker run --rm -p 8080:8080 \
  -e ConnectionStrings__Database -e ADMIN_EMAIL -e ADMIN_PASSWORD \
  -e AllowedOrigins__0=https://www.example.com \
  newspace-api
```

The independent multi-stage image uses `mcr.microsoft.com/dotnet/sdk:10.0` to build and `mcr.microsoft.com/dotnet/aspnet:10.0` to run as the image's non-root application user. It listens on port 8080 by default. `ASPNETCORE_URLS` or `PORT` can override listening configuration. The Dockerfile-specific ignore file excludes frontend, build caches and local secrets.

Place the API behind a TLS-terminating reverse proxy, configure the frontend's `apiUrl` to its HTTPS origin, and set the frontend origin explicitly in `AllowedOrigins`. Do not use wildcard credentialed CORS. No credentialed cookies are used. HTTP loopback fallback origins are enabled only in Development. Unconfigured production CORS permits no cross-origin browser access.

Rate limits use the socket peer IP by default. If a reverse proxy is used, configure its exact IP in `TrustedProxies` and have it overwrite `X-Forwarded-For` / `X-Forwarded-Proto`. Only one proxy hop is trusted. Do not trust arbitrary internet client forwarding headers or leave an unrestricted direct path around the proxy. For a multi-node deployment, add a gateway/shared rate limiter: the built-in per-IP limits are intentionally per-process, not distributed.

Readiness is `GET /api/health`; HTTP 200 with `{"status":"ready"}` is returned only after a live database query succeeds. Database outage returns HTTP 503 with `{"status":"unavailable"}`. Startup is fail-fast rather than serving misleading readiness while migrations or initial setup are incomplete. ASP.NET handles graceful process shutdown.

## Authentication

`POST /api/auth/login` accepts `{ "email": "…", "password": "…" }` and returns:

```json
{ "token": "opaque-random-token", "expiresAt": "UTC ISO-8601 timestamp", "user": { "email": "administrator email" } }
```

Include `Authorization: Bearer <token>` on every protected call. Tokens contain 256 bits of cryptographic randomness; only their SHA-256 digest is stored in PostgreSQL. Sessions last eight hours, persist across app restarts, and are checked against the database on every authenticated request. Passwords use built-in PBKDF2-HMAC-SHA256 with 600,000 iterations, unique 256-bit salt and a 256-bit derived key, compared with `CryptographicOperations.FixedTimeEquals`. Unknown-account login performs the same password-derivation workload. Login and password change are serialized with the administrator row lock to prevent old-password sessions from surviving a concurrent change.

- `GET /api/auth/me` → `{email}`; 401 for an expired/revoked/invalid session.
- `POST /api/auth/logout` → `{message}`; revokes the current session.
- `POST /api/auth/password` with `{currentPassword,newPassword}` → `{message}`. New passwords require 12–256 characters, no control characters, and must differ from the old password. **All** of this user's sessions are revoked; sign in again.

There is no registration endpoint and no automatic recovery-email flow.

### Explicit administrator reset CLI

Stop/coordinate application maintenance and supply `ConnectionStrings__Database`, `ADMIN_EMAIL` matching an existing administrator, and an explicit new `ADMIN_PASSWORD` through environment variables. Then run:

```bash
dotnet ./artifacts/api/NewSpace.Api.dll --reset-admin
# Or from the source working tree:
dotnet run --project backend/NewSpace.Api.csproj -c Release --no-build -- --reset-admin
```

The reset applies migrations safely, resets **only the matching administrator**, revokes all of that account's sessions, reports completion and exits **without starting an HTTP server**. An unknown email is refused instead of silently creating another account. On a completely uninitialized database, this explicit mode can bootstrap the first account and seed content. Remove reset secrets from subsequent normal runtime configuration.

## API contract

All request/response properties use camelCase. Public text is plain text; the API does not execute assets, render HTML, send email or make external URL requests.

| Endpoint | Request / successful response |
|---|---|
| `GET /api/content` | Full **published SiteDocument**, directly, no wrapper. |
| `POST /api/inquiries` | `{name,email,organization,service,phone,message,locale,website}` → HTTP 201 `{id,message}` **only after the DB insert succeeds**. |
| `GET /api/admin/content` | `{document,version,publishedVersion,updatedAt}` (draft document). |
| `PUT /api/admin/content` | `{document,expectedVersion}` → same CMS response, increments draft version; stale version returns 409. |
| `POST /api/admin/content/publish` | `{expectedVersion}` → same CMS response. Transaction locks the draft, snapshots published content and records a revision; stale version returns 409. |
| `GET /api/admin/revisions?take=50&offset=0` | Array `[{id,version,publishedAt}]`, newest first. Repeat publishing of an unchanged version is idempotent (one revision per version). |
| `POST /api/admin/revisions/{id}/restore` | `{expectedVersion}` → same CMS response; restores the revision **as a new draft**, not directly to public content. Missing revision/stale draft returns 409. |
| `GET /api/admin/inquiries?take=50&offset=0` | Array `[{id,name,email,organization,service,phone,message,locale,status,createdAt,notes}]`, newest first. |
| `PATCH /api/admin/inquiries/{id}` | `{status,notes}` → updated inquiry, or 404. |
| `DELETE /api/admin/inquiries/{id}` | HTTP 204 after permanent privacy cleanup, or 404. |
| `GET /api/admin/stats` | `{inquiries,newInquiries,publishedVersion,draftVersion}`. |
| `POST /api/admin/media` | Multipart, exactly one field `file` → HTTP 201 `{url:"/api/media/{id}",name}`. |
| `GET /api/media/{id}` | Public DB-backed bytes with detected Content-Type; PDF is downloaded as an attachment. |

All `/api/admin` operations require a valid DB-backed bearer session. Pagination defaults to 50, permits 1–100 records, and permits offset 0–100000. Large-history management should use a future cursor-based endpoint rather than raising these limits indefinitely.

Inquiry limits: name 2–120, email up to 254 with address validation, organization up to 180, phone up to 40, optional message up to 6000, locale `en` or `ar`. Optional missing text fields normalize to empty strings. Service must be `custom-software`, `modernization`, `quality-engineering`, `specialist-teams`, `ai-data` or `not-sure`. A nonempty `website` honeypot is rejected without insertion and never receives a success response. Inquiry status must be `new`, `contacted`, `in-progress` or `closed`; notes are at most 10000 characters. SQL is parameterized.

CMS validation requires schemaVersion 1, all specified settings, both complete English/Arabic locales and all page sections. The immutable packaged seed defines the complete nested shape; required nested labels/arrays cannot silently disappear. IDs must be unique within arrays and match between locales; bilingual structures and array lengths must remain equivalent. Arrays are bounded to 100 items; text, document size and nesting are bounded. Locale strings cannot be empty or raw HTML. Logo/hero/profile references accept only HTTPS or `/assets/` and `/api/media/` paths, never `javascript:`, `data:`, protocol-relative URLs, embedded credentials or traversal. An empty profile URL is intentionally accepted. When starting an already initialized installation without a packaged seed, published content provides the structural template; package the canonical seed for predictable schema evolution.

## Security / operational limits

Login/password operations: 10 per client IP per 10 minutes and 4 concurrent password-derivation operations globally. Inquiry creation: 5 per IP per minute. Uploads: 20 per IP per minute. General concurrency is limited to 100 requests; rejected requests return 429 with JSON and `Retry-After`. ASP.NET rate-limiter partition cleanup manages idle IP partitions; there is no persistent application-maintained IP dictionary. Use gateway limits for large-scale denial-of-service protection and multiple API replicas.

JSON bodies are limited to 1 MB; upload envelopes to 5 MB plus 64 KB, with a 5 MB per-file multipart limit. Accepted files are JPEG, PNG, WebP and PDF with matching extensions and checked byte signatures, independent of the submitted MIME type. SVG, HTML and other file types are rejected. Media is stored in PostgreSQL `bytea`, never executed or written into a served filesystem. Responses include `nosniff`; PDFs additionally use attachment disposition and sandbox CSP. Signature checking is not an antivirus scan or full format decoder: use a scanning pipeline if the owner's threat model requires it. Uploads are **public** immediately via their random URL; do not upload confidential documents or recruitment CVs. Uploaded media and inquiry deletion must be incorporated into the organization's privacy/retention and backup policies.

Security headers avoid blanket `X-Frame-Options` or restrictive `frame-ancestors` rules that would block the intended preview iframe. JSON responses are no-store; uploaded public media URLs are immutable and cacheable. No analytics, email delivery, external asset fetching or scheduled background retention job is installed by this backend. Define application monitoring, database backups/restoration, retention and TLS renewals with the hosting operator.

## Verification boundary

Release build, locked restore/publish and 30 offline schema/password/input/media checks were run successfully in the supplied workspace. PostgreSQL-backed migration/HTTP/auth/CAS/outage tests and a Docker daemon build are separate integration checks; this backend implementation did not start a server or database. See `verification/RESULTS.md` for exact scope.
