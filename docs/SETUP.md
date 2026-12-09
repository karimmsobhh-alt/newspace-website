# Set up New Space locally

This package contains the Design C — Human Expertise bilingual portal: a standalone Angular 21.2 frontend, an ASP.NET Core `net10.0` API, and PostgreSQL accessed through Npgsql. English and Arabic share stable page identifiers; Arabic uses right-to-left layout. The API does **not** serve the Angular application. Use the separate nginx service, Angular development server, or another static host.

## Requirements and package layout

For Docker setup, install Docker Engine or Docker Desktop with the Compose v2 plugin. For manual development, install Node.js 22.23 or a later compatible 22.x release, npm, the .NET 10 SDK, PostgreSQL 16 or later, and `psql`. Angular's compatibility requirements are documented upstream.[1] The package uses its committed npm lockfile; do not replace `npm ci` with an unreviewed dependency upgrade.

`frontend/` is the Angular workspace. Within that folder, `npm ci && npm run build` produces `frontend/dist/portal/browser/`. For the complete package build from the repository root, run `npm --prefix frontend ci` followed by `npm run build`. The root build synchronizes the canonical seed, builds Angular, and generates simple crawlable public snapshots from that seed. Set `BASE_HREF=/YOUR-REPOSITORY/` when building the full package for a repository subpath; use `/` at a site root. `backend/NewSpace.Api.csproj` is the API project. `database/migrations/` contains the SQL schema migrations. `content/seed.json` contains the initial bilingual CMS document and is copied by the API project into published output as `seed.json`; the migrations are copied into `Migrations/`.

The root `Dockerfile` builds only the API using the whole repository as its build context. `docs/frontend.Dockerfile` builds Angular and serves its browser output through nginx. `compose.yaml` connects nginx, the API, and PostgreSQL. Read [DEPLOYMENT.md](DEPLOYMENT.md) for public hosting and [SECURITY.md](SECURITY.md) before accepting real inquiries.

## Quick start with Docker Compose

From the repository root:

```bash
cp .env.example .env
# Generate TWO independent passwords; paste them into .env rather than a commit.
openssl rand -hex 24
openssl rand -hex 24
```

Edit `.env` and fill `POSTGRES_PASSWORD`, `ADMIN_EMAIL`, and `ADMIN_PASSWORD`. The administrator password must contain at least 12 characters. Use a real operator email. Hexadecimal database passwords avoid Npgsql connection-string quoting pitfalls. Windows users can use a password manager to generate equivalent independent passwords and `Copy-Item .env.example .env` in PowerShell.

For this local stack, keep `ASPNETCORE_ENVIRONMENT=Development` and `FRONTEND_ORIGIN=http://localhost:8088`, and leave `API_URL` blank. HTTP loopback CORS is accepted only in Development; public hosting must use Production and HTTPS origins. nginx forwards browser requests from `/api/` to the API, so frontend and API are same-origin. `SITE_URL` may remain blank until a real public site exists.

Once credentials are supplied, this single command builds and starts all three services:

```bash
docker compose up --build -d
```

Open `http://localhost:8088/` (Arabic), `http://localhost:8088/en` (English), or `http://localhost:8088/admin`. Use `localhost` consistently: `http://127.0.0.1:8088` is a different browser origin. The API is accessible locally at `http://127.0.0.1:8080`; PostgreSQL deliberately has no published host port. Uploaded media is stored in PostgreSQL rather than an API filesystem volume. Both HTTP listeners bind only to the host's loopback address.

```bash
docker compose ps
docker compose logs --tail=100 api
curl --fail http://127.0.0.1:8080/api/health
curl --fail http://localhost:8088/api/content
```

PostgreSQL readiness is checked with `pg_isready`. nginx starting does not prove that API initialization has completed: verify the HTTP responses and API logs. The API applies outstanding SQL migrations under a database lock on startup and seeds content only when content is missing. Existing CMS content is not overwritten on restart.

`docker compose stop` stops services and retains their data. `docker compose down` removes containers and the network but retains named volumes. **Do not run `docker compose down -v` on data you need**: it removes the database, including all uploaded media, content, and inquiry records. Database credentials initialize a new PostgreSQL volume only; changing `.env` does not change an existing database role password. Rotate the role password inside PostgreSQL and update the API connection string together.

## Manual development without Docker

Create a dedicated local database role and database using your PostgreSQL administrator account. On a conventional Linux package installation:

```bash
sudo -u postgres createuser --pwprompt newspace
sudo -u postgres createdb --owner=newspace newspace
```

On macOS or Windows, use `createuser --pwprompt newspace` and `createdb --owner=newspace newspace` with the administrator connection details appropriate to your installation. Use a generated password. The app role needs permission to apply the package's migrations in its database; do not use a shared production superuser as the application account.

In a Bash terminal at the repository root, set the API process environment. `.env` is a Compose input; `dotnet run` does not automatically load it.

```bash
read -r -s -p 'Database password: ' DB_PASSWORD; printf '\n'
export ConnectionStrings__Database="Host=127.0.0.1;Port=5432;Database=newspace;Username=newspace;Password=$DB_PASSWORD"
unset DB_PASSWORD
export AllowedOrigins__0='http://localhost:3000'
export ASPNETCORE_URLS='http://0.0.0.0:8080'
export ASPNETCORE_ENVIRONMENT='Development'
read -r -p 'First administrator email: ' ADMIN_EMAIL
export ADMIN_EMAIL
read -r -s -p 'First administrator password, minimum 12 characters: ' ADMIN_PASSWORD; printf '\n'
export ADMIN_PASSWORD

dotnet restore backend/NewSpace.Api.csproj
dotnet build backend/NewSpace.Api.csproj --configuration Release
dotnet run --project backend/NewSpace.Api.csproj --no-launch-profile
```

For PowerShell, set the equivalent variables with `$env:ConnectionStrings__Database`, `$env:AllowedOrigins__0`, `$env:ASPNETCORE_URLS`, `$env:ADMIN_EMAIL`, and `$env:ADMIN_PASSWORD` in that terminal. Prefer your local secret manager or masked input rather than putting literal passwords into command history. Environment variables supplied to one terminal are not automatically available to another.

In a second terminal:

```bash
cd frontend
npm ci
npm run build
# Development proxy is included; bind only to loopback.
npx ng serve --host 127.0.0.1 --port 3000 --proxy-config proxy.conf.json
```

Open `http://localhost:3000/en`. `frontend/proxy.conf.json` forwards `/api/**` to `http://127.0.0.1:8080`. The supplied `npm start` script is also a development convenience, but its wide bind must not be exposed on an untrusted network. Do not deploy the Angular development server as your production server.

## Configuration rules

`frontend/public/config.json` is a **public**, runtime-loaded JSON file:

```json
{"apiUrl":"","siteUrl":""}
```

A blank `apiUrl` means requests go to the browser's current origin at `/api/content` and other `/api/*` endpoints. This is appropriate only when that origin has a working API proxy, as in Compose or the Angular development server. For separate static hosting, use the actual API origin, for example `{"apiUrl":"https://api.your-real-domain.com","siteUrl":"https://www.your-real-domain.com"}`. Do not append `/api` to `apiUrl`. The frontend adds endpoint paths itself.

`/assets/...` CMS references resolve relative to Angular's configured base href. `/api/media/...` references resolve against the API origin. Avoid manually rewriting local asset references into domain-root URLs on GitHub project Pages.

The API reads `ConnectionStrings__Database` as an Npgsql connection string, and `AllowedOrigins__0`, `AllowedOrigins__1`, and so on as exact allowed browser origins. An origin contains scheme, host, and optional port, but no path and no trailing slash. For `https://YOUR-ACCOUNT.github.io/YOUR-REPOSITORY/`, allow `https://YOUR-ACCOUNT.github.io`, **not** the repository URL. `ADMIN_EMAIL` and `ADMIN_PASSWORD` bootstrap the first operator only; they are not frontend variables and must never be written into `config.json`.

## Confirm a real connection before using the CMS

A successful public page render alone is not proof of an API connection. If loading public API content fails, the site can show the bundled seed content. This is a read-only fallback, not a functioning CMS or successful inquiry submission. Look for the content-source indication and inspect `/api/content` in the browser network panel.

Sign in with your supplied operator account, load the draft, save a small test change, and confirm it remains unpublished in another unauthenticated browser window. Publish deliberately and refresh that window to confirm the API's public content changed. Submit a clearly labeled test inquiry and check that it appears in the authenticated inquiry dashboard. Failed or disconnected submission must not show a success message.

Publishing changes PostgreSQL content and the hash-routed live UI; it does not require an Angular rebuild. The root build's separate crawlable snapshots reflect the seed at build time, not later CMS publication. Refresh those snapshots through an approved content/build process when their text needs to change. Editing `content/seed.json` after first startup is not a CMS update and does not overwrite saved content. See [CMS-GUIDE.md](CMS-GUIDE.md) for draft handling, safe saves, and publication.

The instructions above are deployment procedures, not claims of completed Docker, cloud, or IIS testing. Consult the package's validation results for checks actually executed.

## References

[1]: https://angular.dev/reference/versions "Angular version compatibility"
