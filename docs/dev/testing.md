# Tests

Read this when adding tests or running `RngHelpdesk.Infrastructure.Tests`.

| Project | What it covers |
|---|---|
| `RngHelpdesk.Domain.Tests` | Unit tests of the `User` aggregate's behavior methods. |
| `RngHelpdesk.Operations.Tests` | Command/query handlers, via the shared `OperationsTestFixture` (see ADR 0004). |
| `RngHelpdesk.Api.Tests` | Controllers constructed directly, with the same in-memory collaborators `Program.cs` would wire. No `WebApplicationFactory`/HTTP host. |
| `RngHelpdesk.Infrastructure.Tests` | Integration tests against a real Postgres started per test class by `Testcontainers.PostgreSql`. `MigrationFixture` (in `MigrationTests.cs`) is the shared `IClassFixture` other Postgres-backed tests build on. |

The first three need nothing external. CI runs all four.

## Infrastructure tests on Podman

Infrastructure tests need Docker or a Docker-API-compatible engine. Podman works (confirmed on
Windows with `podman machine`); Testcontainers talks to whatever `DOCKER_HOST` points at:

```powershell
podman machine start                                   # if not already running
$env:DOCKER_HOST = "npipe://./pipe/podman-machine-default"
dotnet test RngHelpdesk.Infrastructure.Tests
```

The pipe URI has **two** slashes after the scheme (`npipe://./pipe/...`). The four-slash form some
Docker Desktop examples use is rejected by Docker.DotNet with "The endpoint is not a npipe URI."
