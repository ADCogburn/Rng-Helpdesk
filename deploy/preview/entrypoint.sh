#!/usr/bin/env bash
# Starts a throwaway Postgres, applies the migrations, runs the API and seeds sample data.
# Everything lives on the container's disk and starts fresh after the container sleeps.
set -euo pipefail

PGBIN=$(ls -d /usr/lib/postgresql/*/bin | head -1)
PGDATA=/var/lib/postgresql/preview
mkdir -p "$PGDATA" && chown postgres:postgres "$PGDATA"

su postgres -c "$PGBIN/initdb -D $PGDATA -A trust" >/dev/null
su postgres -c "$PGBIN/pg_ctl -D $PGDATA -l /tmp/postgres.log -w start" >/dev/null
su postgres -c "psql -q -c \"create role rnghelpdesk_app login superuser\" -c 'create database rnghelpdesk_preview owner rnghelpdesk_app'"
psql -q -h 127.0.0.1 -U rnghelpdesk_app -d rnghelpdesk_preview -v ON_ERROR_STOP=1 -f /preview/migrate.sql >/dev/null

export ConnectionStrings__RngHelpdeskDB="Host=127.0.0.1;Database=rnghelpdesk_preview;Username=rnghelpdesk_app"
export Jwt__Key="${Jwt__Key:-$(head -c 48 /dev/urandom | base64 -w0)}"

cd /app
dotnet RngHelpdesk.Api.dll &
api=$!

(
  for _ in $(seq 1 120); do
    curl -fsS http://127.0.0.1:8080/health >/dev/null 2>&1 && break
    sleep 1
  done
  /preview/seed.sh http://127.0.0.1:8080 || echo "Seeding failed"
) &

wait "$api"
