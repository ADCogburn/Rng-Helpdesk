---
status: accepted
---

# The design-time DbContext factory reads the connection string from configuration

`AppDbContextFactory` is the `IDesignTimeDbContextFactory<AppDbContext>` the `dotnet ef` CLI uses. It reads `ConnectionStrings:RngHelpdeskDB` from the Api's user-secrets, overridden by the `ConnectionStrings__RngHelpdeskDB` environment variable. The CLI's `--connection` overrides both. No connection string is committed.

When none is set it falls back to a placeholder, `rnghelpdesk_placeholder`, which is not a database. `dotnet ef migrations add` only reads the C# model and never connects, so it works on a fresh clone.

## Consequences

- With user-secrets set up as in `docs/dev/local-setup.md`, `dotnet ef database update` targets the dev database.
- Production is only targeted explicitly, with `--connection` or a variable set for that one command (`docs/dev/deploy-cloudflare.md`). Nothing guards against a production string left in the environment.
