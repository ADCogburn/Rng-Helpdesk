#!/usr/bin/env bash
# Fails when the production database is missing an EF Core migration that the code contains.
# Required migrations = every migration class in RngHelpdesk.Infrastructure/Migrations.
# Applied migrations = rows in "__EFMigrationsHistory" (each migration SQL inserts its own id).
# Needs MIGRATION_CHECK_DATABASE_URL (a read-only Postgres connection URL). See docs/dev/deploy-cloudflare.md.
set -euo pipefail

if [ -z "${MIGRATION_CHECK_DATABASE_URL:-}" ]; then
  echo "::error::MIGRATION_CHECK_DATABASE_URL is not set, so the schema can't be checked. Add it under Settings > Secrets and variables > Actions (docs/dev/deploy-cloudflare.md, step 4)."
  exit 1
fi

dir="RngHelpdesk.Infrastructure/Migrations"
required=$(find "$dir" -maxdepth 1 -name '*.cs' ! -name '*.Designer.cs' ! -name '*ModelSnapshot.cs' -printf '%f\n' | sed 's/\.cs$//' | sort)
if [ -z "$required" ]; then
  echo "::error::No migrations found in $dir; refusing to deploy."
  exit 1
fi

applied=$(psql "$MIGRATION_CHECK_DATABASE_URL" -X -A -t -v ON_ERROR_STOP=1 \
  -c 'SELECT "MigrationId" FROM "__EFMigrationsHistory"' | sort)

missing=$(comm -23 <(echo "$required") <(echo "$applied"))
if [ -n "$missing" ]; then
  echo "::error::Production database is behind the code. Not deploying. Missing migrations:"
  echo "$missing" | sed 's/^/  - /'
  echo "Run each migration's SQL in Neon's SQL Editor, then re-run this workflow."
  exit 1
fi

echo "Schema is up to date ($(echo "$required" | wc -l) migrations applied)."
