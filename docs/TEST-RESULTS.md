# Validation record

Validated in the task's isolated Ubuntu development sandbox on **8 December 2026**. The database was a dedicated local PostgreSQL 16 database, not a hosted production database. No customer inquiries or external emails were used. This is an implementation validation record, not a production-security certification.

## Executed successfully

| Area | Evidence |
| --- | --- |
| Angular strict check | `npm run typecheck` / `ngc -p tsconfig.app.json --noEmit` passed. Strict TypeScript and Angular template checking are enabled. |
| Angular production build | Root `npm run build` passed; production frontend output includes bundled fonts/logo/hero, content/config, and 26 bilingual public HTML snapshots. |
| Clean extracted package | ZIP integrity and per-file SHA-256 manifest passed. A clean extraction installed frontend with `npm ci`, passed strict checking, built Angular/static snapshots, restored .NET dependencies in locked mode and built the API. No `.env`, local credentials, dependency caches or test records were included. |
| .NET API build | Release `net10.0` build succeeded; warnings are treated as errors. |
| Backend publish | Publish output includes the API assembly, Npgsql runtime dependencies, `seed.json` and `Migrations/001_initial.sql`. |
| Backend offline contracts | 30 checks passed for bilingual schema, unsafe/unknown content, stable IDs, optional inquiry fields and bounds, password/token behavior, and JPEG/PNG/WebP/PDF signature validation. |
| Real local API/DB integration | 20 checks passed through HTTP against PostgreSQL: readiness, direct bilingual public content, unauthenticated CMS/inquiry rejection, invalid and valid login, bearer identity, draft/public separation, stale save/publish conflicts, atomic bilingual publication and history, unsafe media-URL rejection, source restoration, valid English/Arabic inquiries and rejected invalid email/honeypot, follow-up persistence, pagination bounds, media byte round-trip and rejection, exact-origin CORS, overview statistics, password revocation, original password restoration and logout revocation. |
| Managed Preview services | Angular listens on port 3000 and API on 8080 through the project's managed runtime declarations; direct HTTP checks returned 200 for the app, route manifest, API proxy health/content, hero and seed. |
| Workflow/config checks | Pages and CI YAML parsed; Pages uses the full root build and repository base metadata; public API configuration rejects missing/HTTP/path-bearing/credential-bearing origins. Compose binds public listeners only to loopback and does not publish PostgreSQL. |

The integration script restored the original approved public document after its draft/publication checks and restored the original **local-only** administrator password after rotation tests. It deleted its own temporary inquiry records through protected API endpoints. Temporary media records were removed by exact test IDs from the isolated local database. No local credentials or session tokens are included in the delivered source/archive.

## Read-only implementation review

A separate read-only review traced the public UI, CMS, API, PostgreSQL schema, container paths, Pages workflow and documentation against the approved outcomes. No P0/P1 implementation blocker was found. Its confirmed lower-severity findings were addressed: the dashboard can load older inquiry pages, published mobile/copyright fields are rendered, and public name/organization limits match API validation. Strict Angular checking and the affected production/static build were re-run successfully.

## Boundaries and operator checks

Docker is not installed in this sandbox, so a Docker daemon image build and Compose startup were **not executed**. The delivered Docker paths and copied project/seed/migration files were reviewed. GitHub Actions/Pages deployment, external API/container/database hosting, Windows/IIS hosting, public HTTPS, provider-specific PostgreSQL TLS and database backup restoration were **not executed**. Follow the guides and validate them on the chosen host.

No browser, screenshot, Playwright or device acceptance test was performed. Responsive/RTL/accessibility behavior was checked through source structure, diagnostics and compilation; the user should inspect Preview and perform final browser/device checks, including the same-tab authenticated draft preview and form error states, on the target host.

Static public snapshots are generated from the build's seed, not directly from later CMS publications. Normal Angular pages load published API content and can fall back to the bundled seed if the API is unavailable. CMS and inquiry submission require a real API connection and never synthesize a successful response. No SMTP notifications, antivirus engine, distributed rate limiter, automatic retention purge or public registration is claimed.

## Re-running focused checks

```bash
npm --prefix frontend ci
npm run typecheck
npm run build
dotnet restore backend/NewSpace.Api.csproj --locked-mode
dotnet build backend/NewSpace.Api.csproj -c Release --no-restore
dotnet run --project backend/verification/NewSpace.Api.ContractTests.csproj -c Release -- content/seed.json
```

The mutating HTTP checks are in `scripts/test-api.mjs`. Use only with an isolated loopback API/database, explicit test administrator environment variables, and `ALLOW_DESTRUCTIVE_TESTS=1`. The script refuses non-loopback API hosts; never adapt it to production or real customer data without a separate, reviewed test procedure.
