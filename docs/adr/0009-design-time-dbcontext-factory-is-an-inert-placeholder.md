---
status: accepted
---

# The design-time DbContext factory uses an inert placeholder connection string

`AppDbContextFactory` is the `IDesignTimeDbContextFactory<AppDbContext>` the `dotnet ef` CLI uses. It connects to a hardcoded, passwordless `rnghelpdesk_design` database that is not provisioned anywhere. `dotnet ef migrations add` only reads the C# model, so it never opens that connection, and the factory needs no credentials or running host. The name is arbitrary; it is not a real environment.

## Consequences

- `dotnet ef database update` through this factory fails by design. Migrations are applied by hand with an explicit connection (`docs/dev/local-setup.md`, `docs/dev/deploy-cloudflare.md`).
