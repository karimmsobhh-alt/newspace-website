# Backend verification

Verified in the supplied workspace on 2026-12-08 with .NET SDK 10.0.404 / .NET runtime 10.0.15.

- `dotnet restore backend/NewSpace.Api.csproj --locked-mode`: successful; Npgsql 10.0.0 pinned in `packages.lock.json`.
- Release build with `TreatWarningsAsErrors=true`: successful.
- `dotnet publish backend/NewSpace.Api.csproj -c Release --no-restore -o /tmp/newspace-backend-publish /p:UseAppHost=false`: successful; canonical seed and migration SQL packaged.
- Offline verification console project: **30 checks passed**. No API or PostgreSQL process was started.

Checks cover the actual bilingual canonical seed; missing locales and nested keys; unsupported/wrong-type schemaVersion; empty translations; HTML rejection; javascript/data/protocol-relative URLs and encoded traversal; bilingual ID mismatch and duplicate IDs; nonempty required arrays; unknown root fields; allowed asset/media/HTTPS references; optional inquiry fields; six allowed service IDs; invalid email, service, control characters and length bounds; password bounds, unique salts and PBKDF2 verification; 256-bit opaque token generation; and JPEG/PNG/WebP/PDF signatures with disallowed HTML/SVG rejection.

The tests use the same public `ContentValidator`, `Input`, `PasswordService`, `SessionAuthenticationHandler.NewToken` and `MediaValidation` helpers as the production application. Media fixtures are signature test data, not claims of full image/PDF decoding.

## Remaining parent-owned integration checks

Run against a real PostgreSQL database: bootstrap and restart persistence; missing-bootstrap fail-fast; checksum migration handling; public content shape; protected endpoints/401; accepted inquiries versus honeypot/invalid input; content save/publish stale-version 409 and draft isolation; revision restore; persistent sessions and revocation after logout/password reset/change; inquiries patch/delete/stats; uploads and PDF attachment; rate-limit 429; configured/unconfigured CORS; health during database outage. Also build the Docker image using the repository-root context when a Docker daemon is available.
