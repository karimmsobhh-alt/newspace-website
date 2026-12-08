# PostgreSQL database

`migrations/001_initial.sql` defines the initial CMS, revision, inquiry, administrator, opaque-session and media schema. `seed-content.json` is owned by the content author and is not generated or modified by the backend. The backend packages `content/seed.json` as its canonical startup seed; both seed files should remain identical as part of content delivery.

## Migration runner

The ASP.NET backend applies migrations at startup using a PostgreSQL **transaction-scoped advisory lock** (key `910047631`). It creates `schema_migrations` if missing, stores numeric filename version, filename, SHA-256 checksum and applied timestamp, and applies each previously unapplied numbered `.sql` file in filename order. The lock, migrations, initial-account setup and initial-content seed commit together. Any failure rolls back. Lock waiting is bounded to 30 seconds; initialization has a two-minute application timeout.

Do not manually run the SQL before the application unless you also have an intentional migration-history reconciliation plan: the migration runner expects to create the first schema itself. Provide an empty PostgreSQL application database and a role with schema-create/table privileges for first setup. Use a dedicated database/schema context; default PostgreSQL search-path behavior applies.

Applied SQL is **immutable**. Add new migrations such as `002_descriptive_change.sql`, preserving fixed-width numeric prefixes for lexical order. Changed checksums fail startup rather than silently changing existing tables. Review and back up production data before adding a migration. For operations that require nontransactional PostgreSQL commands (e.g. certain concurrent index operations), plan an explicit maintenance step rather than adding them blindly to this transactional runner.

## Tables and persistence

- `admin_users`: normalized unique email, strong PBKDF2 password hash, timestamps. No public registration.
- `admin_sessions`: SHA-256 digests of random tokens, eight-hour expiry, user foreign key. Current logout removes one row; password change/reset removes all user sessions.
- `site_content`: single row (`id=1`) containing separate draft/published JSONB snapshots and monotonically increasing draft version. Publishing does not modify the draft version.
- `content_revisions`: one published snapshot per version, publication time, optional publisher reference. Initial seed is revision/version 1.
- `inquiries`: validated service/locale/status and bounded text fields. Optional fields are empty strings. API deletion permanently removes the row; backups may retain it under the operator's policy.
- `media`: bounded 5 MB `bytea`, checked MIME-type allowlist and upload metadata. URLs are public; only authenticated admins can create media.

Only missing site data is seeded. A new packaged seed **never overwrites** existing drafts, published snapshots, revisions, users or inquiries. Initial credentials must be explicitly supplied as `ADMIN_EMAIL` / `ADMIN_PASSWORD` when there are no users. Missing or invalid credentials fail the initial transaction with a clear setup error.

## Operations

See `backend/README.md` for connection strings, TLS, safe startup and the `--reset-admin` CLI. Use PostgreSQL backups (`pg_dump` or provider-managed backup) and test restoration in a separate environment. Application sessions, revision snapshots and media are database data and need the same backup controls as inquiries. Retention cleanup is an organizational decision, not an unapproved automatic deletion job. Expired session rows are cleaned in bounded batches during successful login and are never accepted after their expiry, even before cleanup.

The backend implementer did not install/start PostgreSQL or execute database-backed integration tests; the parent integration task owns local database/service setup and HTTP testing.
