# New Space — bilingual corporate portal

The complete **Design C — Human Expertise** implementation: editorial typography, warm neutral surfaces, navy and teal identity, the supplied New Space logo, and locally bundled illustrative collaborative-team photography. Public pages are English and Arabic with right-to-left Arabic presentation and equivalent-page language switching.

## Technology and scope

**Angular 21.2 + TypeScript** powers the public portal and content studio. **ASP.NET Core / .NET 10 LTS** provides the API. **PostgreSQL 16+** stores published and draft bilingual content, publication snapshots, administrator accounts and revoked/active session hashes, inquiries, follow-up notes, and public media. This preserves the Angular/.NET/PostgreSQL technology family used for TTB while replacing end-of-support .NET 7 with a supported LTS runtime.

Public pages cover home, five solutions with detail pages, three sectors, delivery methodology, vetting, engagement models, company overview, vision/mission/values, contact, privacy, and careers. The English/Arabic initial document is based on the supplied website-content PDF and the earlier approved editorial adjustments. Commercial identifiers and ecosystem names are included for owner review but **hidden by default pending verification**; this is a display setting, not confidentiality. The company-profile download remains absent until an approved PDF is uploaded. The generated hero image depicts fictional people, not verified company employees.

The private CMS has **self-hosted email/password login, no public registration, no Manus dependency, no shipped administrator credentials**. Edit both languages and shared settings; save a private draft, preview it in the authenticated tab, then explicitly publish the saved version. Optimistic version checks reject stale saves and publications rather than overwriting another editor. Upload approved public JPEG/PNG/WebP/PDF media up to 5 MB, review publication history, and manage consultation inquiries and follow-up statuses. Sessions last eight hours; logout and password changes revoke them in PostgreSQL.

## Start here

- [Local setup: Docker or manual development](docs/SETUP.md)
- [GitHub Pages, separate API/database, Docker server and IIS hosting](docs/DEPLOYMENT.md)
- [Content editing, draft preview, publication and inquiries](docs/CMS-GUIDE.md)
- [Production security and administrator recovery](docs/SECURITY.md)
- [Executed validation and remaining deployment checks](docs/TEST-RESULTS.md)
- [Content provenance and owner launch review](content/CONTENT-NOTES.md)
- [Design and bilingual layout notes](docs/DESIGN.md)

### Important hosting distinction

**GitHub Pages hosts only the Angular frontend. It cannot run the API or PostgreSQL.** Deploy the API and persistent database separately with HTTPS, then set GitHub repository variables `API_URL` to that API's HTTPS origin and optionally `SITE_URL` to the real frontend URL. Enable GitHub Actions in Settings → Pages. The included `.github/workflows/pages.yml` builds and deploys the frontend with the correct repository base path. Database passwords and administrator credentials belong in the API host's secret configuration, never in these public variables or frontend files.

The interactive routes use ordinary path URLs, such as `/` and `/solutions` (Arabic, the default language), `/en` and `/en/solutions` (English) and `/admin`, after the site base. Old `/ar/...` links redirect to the unprefixed Arabic paths. Root builds generate public HTML entry pages for both languages and their public detail paths, an `admin/index.html` shell, and a `404.html` app shell so deep links work on GitHub Pages without server rewrites. These snapshots contain public seed content at **build time**; they are not live server rendering, and CMS publication does not regenerate them. Angular fetches the current published content from the API on each load. Keep the seed snapshots synchronized with approved content through a rebuild when needed.

If the API is unavailable, public pages can show the bundled seed, but **login, saving, publication, uploads and inquiry submission do not fake success**. Consultation inquiries are stored in the dashboard; **SMTP/email notifications are not implemented**, so assign an operator to monitor them.

## Source structure

```text
frontend/           Angular public portal and protected content studio
  public/assets/    Supplied logo, favicon, portable team image
  public/config.json  Public API/site URL configuration
backend/            .NET 10 API, validation, authentication, PostgreSQL access
  verification/     Offline schema/security/media contract checks
database/           SQL migration and bilingual seed copy
content/            Canonical bilingual seed and editorial provenance
docs/               Setup, operation, deployment, security and validation guides
scripts/            Root build, public snapshots, local API start and API tests
.github/workflows/  Frontend Pages deployment and frontend/backend CI
compose.yaml        Separate nginx frontend, API and PostgreSQL local stack
Dockerfile          API container build from repository root
```

## Build from source

Install Node.js 22.23+ within the supported 22.x line, npm, and the .NET 10 SDK. PostgreSQL is required to **run** the API, not to compile it.

```bash
npm --prefix frontend ci
npm run typecheck
npm run build
# For a Pages repository path on Bash:
BASE_HREF=/YOUR-REPOSITORY/ npm run build

dotnet restore backend/NewSpace.Api.csproj --locked-mode
dotnet build backend/NewSpace.Api.csproj -c Release --no-restore
dotnet publish backend/NewSpace.Api.csproj -c Release --no-restore -p:UseAppHost=false -o artifacts/api
```

The frontend output is `frontend/dist/portal/browser/`. API publish output includes the bilingual `seed.json` and immutable SQL `Migrations/`. Configure an explicit database connection, exact frontend CORS origin, and first-administrator credentials before starting the API; see SETUP. On Windows PowerShell use `$env:BASE_HREF='/YOUR-REPOSITORY/'` before `npm run build`.

For the offline backend checks:

```bash
dotnet run --project backend/verification/NewSpace.Api.ContractTests.csproj -c Release -- content/seed.json
```

`scripts/test-api.mjs` is a **mutating, loopback-only test for an isolated local database** and requires explicit `ALLOW_DESTRUCTIVE_TESTS=1`. Never use it against real customer data or production. It tests authenticated operations, restores the original public content and administrator password, and deletes its own inquiry records. The guide records the actual checks executed for this delivery.

## Optional prebuilt files in the ZIP

The delivered ZIP also contains `release/frontend/` and `release/api/` as conveniences. The frontend is built for `/` with blank public URLs; configure its `config.json` and serve it over HTTP(S), not directly with `file://`. For GitHub project Pages, use the workflow/source build so the base path is correct. Run the API DLL with the .NET 10 ASP.NET Core runtime and explicit server-side configuration, for example `dotnet release/api/NewSpace.Api.dll`. The API does not host the frontend itself. Rebuild the source for release changes.

## Launch ownership

The package is not an external production deployment. Docker daemon builds, GitHub Actions execution, Windows/IIS, public HTTPS, provider-specific database TLS, backup restoration, and browser acceptance on the target host remain operator checks. Have the owner review company information, contact channels, credentials/partner permissions and the bilingual privacy notice against the actual hosting and data-handling arrangements before launch. Do not publish `.env`, local test credentials, database dumps, inquiry exports, or private tokens.
