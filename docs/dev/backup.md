# Production database backup

`.github/workflows/db-backup.yml` takes a full `pg_dump` of the production Neon database on the 1st
of each month (03:00 UTC) and on demand (**Actions → Monthly database backup → Run workflow**). The
dump covers every schema; projections rebuild from the event store.

Each run: dumps, restores the dump into a throwaway Postgres 17 service, checks that
`eventstore.event_store` and `identity.auth_users` are non-empty and not larger than the source,
uploads to R2 as `monthly/rnghelpdesk-YYYY-MM.dump`, then deletes dumps beyond the newest 12 except
every January dump, which is kept forever. Any failure posts to a Discord webhook.

## One-time setup

1. In Neon's SQL Editor run `migrations/pr156-backup-reader-role.sql` (project files) with a real
   password. The role is read-only (`pg_read_all_data`).
2. Create a private R2 bucket (no public access) and an R2 API token with Object Read & Write on it.
3. Add these repository secrets (**Settings → Secrets and variables → Actions**):

| Secret | Value |
| --- | --- |
| `BACKUP_DATABASE_URL` | `postgresql://backup_reader:<password>@<direct host>/<db>?sslmode=require` (direct, not pooled) |
| `R2_ACCOUNT_ID` | Cloudflare account id |
| `R2_BUCKET` | bucket name |
| `R2_ACCESS_KEY_ID` / `R2_SECRET_ACCESS_KEY` | R2 API token credentials |
| `BACKUP_DISCORD_WEBHOOK` | Discord webhook URL for failure alerts |

Keep the workflow's `PG_VERSION` and the `postgres:17` service image at or above Neon's Postgres
major version.

## Restore

1. Download the dump from the R2 bucket (dashboard, or `aws s3 cp --endpoint-url
   https://<account>.r2.cloudflarestorage.com s3://<bucket>/monthly/rnghelpdesk-YYYY-MM.dump .`).
2. Create an empty database and restore:
   `pg_restore --no-owner --no-privileges --dbname "<target url>" rnghelpdesk-YYYY-MM.dump`
3. Point `ConnectionStrings:RngHelpdeskDB` at it and start the API; projections replay on startup.
