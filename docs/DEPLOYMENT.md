# Deploy the portable portal

GitHub Pages hosts static frontend files only. It cannot run ASP.NET Core or PostgreSQL.[1] A functioning CMS and consultation form require a separately running API and persistent PostgreSQL database. Alternatively, host the supplied nginx frontend and API together on a Docker-capable server. No cloud account purchase or production deployment is performed by the package itself.

## GitHub Pages frontend with a separate HTTPS API

Deploy the API first using the Docker or managed-container instructions below. Give it a real public HTTPS origin, for example `https://api.your-real-domain.com`, and verify `GET /api/health` and `GET /api/content`. Set the API's `AllowedOrigins__0` to the exact Pages browser origin, such as `https://YOUR-ACCOUNT.github.io`, without a trailing slash or repository path.

Push the complete package, including `frontend/package-lock.json`, to a GitHub repository. If its production branch is not `main`, update the branch filter in `.github/workflows/pages.yml`. In **Settings → Pages → Build and deployment**, select **GitHub Actions**. In **Settings → Secrets and variables → Actions → Variables**, create:

- `API_URL`: the actual HTTPS **origin** of the separately hosted API. This is required. Do not append `/api`, a container port that is not publicly exposed, a repository path, a query, or credentials.
- `SITE_URL`: optional real public site URL, including the Pages repository path if that is the actual site URL. Leave it blank rather than inventing a canonical domain.

These are public repository configuration variables, not secret credentials. The workflow validates them and writes `frontend/public/config.json`. It fails if `API_URL` is empty because Pages cannot provide a same-origin API. Never put an administrator password, bearer token, database DSN, or private service key into frontend configuration or a frontend build variable.

Run **Deploy Angular to GitHub Pages** manually or push to `main`. The workflow installs Node.js 22.23, runs `npm ci` in `frontend/`, then runs the root `npm run build` with `BASE_HREF` derived from `actions/configure-pages` metadata. The root build synchronizes the seed, builds Angular with the configured base href, and generates crawlable public seed snapshots. A project repository uses `/YOUR-REPOSITORY/`; a root user/organization site or custom domain normally uses `/`. It uploads only `frontend/dist/portal/browser` and deploys that Pages artifact.

The workflow follows GitHub's custom Pages pattern with the `github-pages` environment, `pages: write` and `id-token: write` deployment permissions, and a deployment job dependent on the build.[2] Its official stable action tags were checked against upstream documentation: checkout v6, configure-pages v5, upload-pages-artifact v4, deploy-pages v4, setup-node v7, and setup-dotnet v6.[2] [3] [4] These are verified major tags, not immutable SHA pins; production maintainers can pin the reviewed releases to commit SHAs and keep them updated.

Visit `/` (Arabic, the default) or `/en` (English) after the base path; old `/ar/...` links redirect to the unprefixed Arabic paths. The administrator route is `/admin` after the same base. The router uses ordinary path URLs: the build writes `admin/index.html` and the public snapshot pages, and `404.html` is a full app shell, so refreshing any deep link on Pages still loads the application. Legacy `/#/...` links are converted to path URLs on load. Bundled `/assets/...` references resolve through the base href; uploaded `/api/media/...` references resolve through `API_URL`.

A loaded public page may still be showing the packaged fallback seed if the API is unavailable. Test authentication and a stored test inquiry as well as the public content endpoint. CMS publication updates the API database and is fetched on the next frontend load; no Pages rebuild is needed for CMS text changes. The generated crawlable snapshots are seed-based build-time pages, not server-rendered live CMS content; later publications do not update those snapshots automatically. Rebuild them through the approved content/build process when required. A rebuild or static-file replacement is also needed when you change Angular code or bundled assets. Changing only `config.json` can be done by updating the public file and redeploying the static artifact; the included workflow manages that file for you.

## Docker on an existing server with an HTTPS reverse proxy

Use a Docker-capable Linux server you control, with persistent storage, backups, and firewall access. Follow [SETUP.md](SETUP.md) to create `.env` with generated credentials. Keep the supplied loopback-only port bindings and do not publish PostgreSQL. The root `Dockerfile` must be built from the repository root because the API publish includes root `content/seed.json` and `database/migrations/`. The supplied `docs/frontend.Dockerfile` builds and hosts the Angular hash-routed UI only; it does not run the root static-snapshot generator. If you need the additional crawlable seed snapshots on this host, deploy the root build artifact instead or extend the frontend build to run the root generator.

For public hosting, set `ASPNETCORE_ENVIRONMENT=Production` in `.env`. For a full same-origin site, set `FRONTEND_ORIGIN=https://www.your-real-domain.com`, leave `API_URL` blank, and set `SITE_URL` to your real site URL. Then run:

```bash
docker compose up --build -d
```

Install and run your preferred HTTPS reverse proxy as a host service. A concrete Caddy configuration for `/etc/caddy/Caddyfile` is:

```caddyfile
www.your-real-domain.com {
    reverse_proxy 127.0.0.1:8088
}
```

Point that domain's DNS to the server and allow public TCP 80/443 to the reverse proxy. Keep 8080, 8088, and 5432 off the public firewall. With a public hostname, correct DNS, reachable challenge ports, and a running Caddy service, Caddy obtains and renews HTTPS certificates.[5] Validate and reload the configuration after substituting your actual domain:

```bash
sudo caddy validate --config /etc/caddy/Caddyfile --adapter caddyfile
sudo systemctl reload caddy
curl --fail https://www.your-real-domain.com/api/health
curl --fail https://www.your-real-domain.com/api/content
```

For **Pages plus API-only Docker hosting**, set `ASPNETCORE_ENVIRONMENT=Production` and `FRONTEND_ORIGIN=https://YOUR-ACCOUNT.github.io` and start only the database and API:

```bash
docker compose up --build -d postgres api
```

Use this separate reverse-proxy site:

```caddyfile
api.your-real-domain.com {
    reverse_proxy 127.0.0.1:8080
}
```

Set repository variable `API_URL=https://api.your-real-domain.com` before deploying Pages. The API root is not an Angular website. CORS must match the frontend origin, not the API origin.

If you already use nginx or another edge proxy, configure the equivalent HTTPS virtual host and forward the full `/api/*` path. Do not strip `/api` or route failed API responses into Angular's HTML fallback. Keep request body limits large enough for a 5 MB file plus multipart overhead; the supplied nginx sets 6 MB and the API enforces its own 5 MB file limit. Configure trusted forwarding proxies deliberately, as described in [SECURITY.md](SECURITY.md), rather than accepting forwarded IP headers from the internet.

The supplied Compose stack is a portable development/single-server baseline, not a high-availability platform. Its PostgreSQL bootstrap user owns the local database. On production infrastructure, provision a dedicated application database role and restrict privileges and network access, while retaining the schema permissions required for startup migrations. Protect `.env`, the Docker socket, the reverse proxy, and the host administration account.

## Managed container and managed PostgreSQL

Build the root API image and deploy it to a container service capable of running .NET 10, with an HTTP target port of **8080** by default. If the provider sets `PORT`, leave `ASPNETCORE_URLS` unset and align the service target with that supplied port; the API honors `PORT` when no explicit URL binding is set. Set `ASPNETCORE_ENVIRONMENT=Production`, `ASPNETCORE_URLS=http://0.0.0.0:8080`, `ConnectionStrings__Database` to the provider's Npgsql connection string, `AllowedOrigins__0` to the exact frontend origin, and the first-time `ADMIN_EMAIL`/`ADMIN_PASSWORD` through the provider's server-side secret facilities. Use HTTPS externally.

Use persistent PostgreSQL 16 or later on a private network where possible. Follow the provider's certificate and TLS verification requirements for remote PostgreSQL; prefer verified TLS, such as Npgsql `SSL Mode=VerifyFull`, with the provider's trusted certificate configuration. Do not blindly disable certificate checking. Do not expose the database to all internet addresses.

The API initializes its SQL schema under a PostgreSQL lock and seeds only missing content. Allow it enough startup time, and inspect logs if migrations or bootstrap validation fail. Keep the migration SQL files immutable after application; add a new numbered migration instead. Use an external HTTP readiness probe for `/api/health`. The final ASP.NET runtime image does not assume `curl` or `wget`, so no misleading in-container HTTP health command is shipped.

Uploaded media bytes, bilingual content, publication history, inquiries, password hashes, and session hashes are persisted in PostgreSQL. The API container's filesystem is not the upload store. This supports replacement of API containers without losing their application records, provided the database is retained. Back up the database and plan capacity for media growth. Do not claim the built-in in-memory abuse controls provide distributed enforcement across multiple API replicas; add shared edge controls if scaling horizontally.

## Optional Windows IIS hosting

Use a supported Windows Server and install the **.NET 10 Hosting Bundle**, including the ASP.NET Core Module, for the target architecture. Install IIS first or repair the Hosting Bundle after IIS installation. Follow Microsoft's IIS hosting guide.[6] This is an alternative procedure, not a claim of an executed IIS deployment.

Publish the API on a build machine:

```powershell
dotnet publish backend/NewSpace.Api.csproj --configuration Release --output artifacts/api
```

Deploy the entire `artifacts/api` output, including generated `web.config`, `NewSpace.Api.dll`, `seed.json`, and `Migrations`, to an API IIS site's physical directory. Use a dedicated application pool with **.NET CLR Version: No Managed Code**. Configure HTTPS and set the same database, CORS, and bootstrap variables on the server/IIS application environment; never commit real secrets in a deployed `web.config` sample. The application-pool identity needs read/execute access to the published files and write permission only to explicitly chosen log/temp locations if enabled. Media is database-backed; broad write permission to the application folder is unnecessary. Disable persistent verbose stdout logging after troubleshooting.

Host PostgreSQL separately with private access and an Npgsql DSN; installing IIS does not install PostgreSQL. Never expose its port publicly. Use a separate IIS static site for `frontend/dist/portal/browser/`, built with the correct `--base-href`, and supply the public `config.json` with the API's HTTPS origin. Hash routing avoids requiring a server-side rewrite for normal language and administrator links. The API IIS site does not host the frontend by itself.

## Backup, restore, and update

Database backups include private inquiry records, administrator password/session hashes, and public uploaded files. Restrict access, encrypt off-host storage, and test restoration. Do not place backups inside the public site, Git repository, or build artifact.

For the supplied local/single-server Compose stack, create a custom-format backup:

```bash
umask 077
mkdir -p backups
docker compose exec -T postgres sh -c 'pg_dump -U "$POSTGRES_USER" -d "$POSTGRES_DB" -Fc' > backups/newspace.dump
```

`pg_dump` gives a consistent database snapshot. For an orderly restore, schedule downtime and stop all writers. Verify your target environment and backup before the destructive clean step:

```bash
docker compose stop web api
docker compose up -d postgres
# Replaces objects in the target database; use only the intended recovery target.
cat backups/newspace.dump | docker compose exec -T postgres sh -c 'pg_restore -U "$POSTGRES_USER" -d "$POSTGRES_DB" --clean --if-exists --exit-on-error'
docker compose up -d api web
```

Check API health, content versions, login, a media URL, and inquiry records after restoration. Revoke recovered old sessions as part of the incident/recovery procedure. For managed PostgreSQL use the provider's native backup and point-in-time recovery facilities, plus independently tested recovery practices.

Before a software update, back up PostgreSQL, preserve the current image/release, review new migrations, and build the new API and frontend. Avoid rolling old application code back against an incompatible new schema. CMS content publication is a separate operation and does not require a software deployment.

## Production acceptance checks

Verify both language routes and equivalent-page switching, mobile layouts, logo/hero assets, working document links, the actual public API content source, failed login rejection, authenticated draft save/preview, conflict handling, publication visible only after approval, inquiry persistence, and the dashboard's status updates. Check expiry/revocation, restricted CORS, a rejected unsafe/oversized upload, HTTPS, backup recovery, and failure messaging when the API is disconnected.

Inquiry emails: with `Mail__Host` and credentials configured, each new inquiry is emailed to `info@newspacegroup.sa` with `pmo@newspacegroup.sa` in CC, and the client receives an automatic confirmation in their language from `info@newspacegroup.sa` ("New Space Co.") stating that the advisory team will respond within one business day. Emails are sent in the background after the inquiry is stored, so a mail outage never loses a request; failures are logged. Without `Mail__Host`, no email is sent and the admin dashboard is the only record. Cloudflare Turnstile protects the form when `Turnstile__SecretKey` is set on the API and `turnstileSiteKey` in the frontend `config.json` (repository variable `TURNSTILE_SITE_KEY` for Pages); set both together. Complete the company-credentials, partner-permissions, privacy, contact, and fictional-hero review in [CMS-GUIDE.md](CMS-GUIDE.md) before publishing to a real audience. The source package and these procedures do not imply successful cloud, Docker, or IIS deployment; refer only to actual recorded validation results for executed tests.

## References

[1]: https://docs.github.com/en/pages/getting-started-with-github-pages/creating-a-github-pages-site "GitHub Pages static site hosting"
[2]: https://docs.github.com/en/pages/getting-started-with-github-pages/using-custom-workflows-with-github-pages "GitHub custom Pages workflow"
[3]: https://github.com/actions/setup-node "Official setup-node action"
[4]: https://github.com/actions/setup-dotnet "Official setup-dotnet action"
[5]: https://caddyserver.com/docs/quick-starts/reverse-proxy "Caddy HTTPS reverse proxy quick start"
[6]: https://learn.microsoft.com/en-us/aspnet/core/host-and-deploy/iis/?view=aspnetcore-10.0 "Microsoft ASP.NET Core IIS hosting"
