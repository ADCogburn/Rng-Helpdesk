# Local setup: running the API

Read this before running `RngHelpdesk.Api` for the first time, or when it fails to start with a
Postgres/connection error.

## Postgres is required, even in Development

`RngHelpdesk.Api` needs a reachable Postgres to start. Thresholds are read eagerly before
`builder.Build()` in `Program.cs` (`PostgresRankThresholdProvider.GetThresholdsAsync`), so a bad
connection fails at startup rather than on first request.

The real `ConnectionStrings:RngHelpdeskDB` lives in `dotnet user-secrets`. The committed
`appsettings.json` still carries a stale placeholder (`Host=localhost;Database=rnghelpdesk;
Username=postgres;Password=;`), so a missing user-secret does **not** produce a clean "missing
connection string" error: you get whatever Npgsql error that placeholder hits on your machine (a
SASL/password error if something listens on `localhost:5432`, connection refused otherwise).

## One-time setup

```powershell
podman compose up -d                         # or `docker compose up -d`; starts Postgres from the root docker-compose.yml
dotnet user-secrets set ConnectionStrings:RngHelpdeskDB `
  "Host=localhost;Database=rnghelpdesk_dev;Username=rnghelpdesk_app;Password=rnghelpdesk_dev_password" `
  --project RngHelpdesk.Api
dotnet ef database update --project RngHelpdesk.Infrastructure --startup-project RngHelpdesk.Api
```

- **The migration step is manual.** Nothing calls `Database.Migrate()` at runtime, so a fresh
  database stays schema-less and startup throws `42P01: relation "..." does not exist` until you
  run `dotnet ef database update` yourself.
- **`database update` targets the user-secrets database.** `AppDbContextFactory` (the
  `IDesignTimeDbContextFactory` the `dotnet ef` CLI uses) reads `ConnectionStrings:RngHelpdeskDB`
  from the Api's user-secrets, overridden by the `ConnectionStrings__RngHelpdeskDB` environment
  variable, and `--connection` overrides both. With none set it falls back to a placeholder that is
  enough for `migrations add` but is not a database (ADR 0009).

This Postgres is persistent local dev state (named volume `rnghelpdesk-postgres-data`). It is
separate from the throwaway per-test-class container `RngHelpdesk.Infrastructure.Tests` starts via
Testcontainers.

In Development, startup seeds an `admin`/`password` Owner account (idempotent; safe on every run).

## Troubleshooting

- **Auth failures with a password you know is right, or a database/schema that should exist**:
  check for a second Postgres on port 5432, e.g. a native Windows service
  (`Get-Service *postgres*`). On Windows the native process wins host-originated connections even
  though `podman ps` still shows the container's `0.0.0.0:5432->5432/tcp` mapping.
- **Connection refused after `podman machine stop`/`start`**: port forwarding for already-published
  containers doesn't come back on its own. Run `podman start <container>` once the machine is up.
