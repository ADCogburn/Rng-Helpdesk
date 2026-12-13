---
status: accepted
---

# Async infrastructure layer

The `Infrastructure` layer is async end to end: repositories, read-store interfaces,
`ICredentialStore`, `IRankThresholdProvider`, `IEventStore`, and the command/query handlers
([ADR 0001](0001-command-query-handler-interfaces.md)). Everything talks to Postgres, so a sync
signature would force blocking calls (`.GetAwaiter().GetResult()`) onto async database APIs.

## Decisions

- Async methods take the `Async` suffix and a trailing `CancellationToken ct = default`; handlers
  pass through the token their `Handle(...)` receives.
- "Not found" is a nullable return (`Task<UserSummaryReadModel?> GetByIdAsync(...)`), not an `out`
  parameter (illegal on `async` methods) and not a `(bool Found, T? Value)` tuple. No caller needs to
  tell "found a null-valued record" from "not found".
- **`IEventDispatcher.Dispatch` and `IProjectionHandler.Project` stay synchronous.** Projections are
  in-memory dictionaries rebuilt on startup, so these methods only mutate memory and never await
  I/O. Keep them sync: making them async would add no concurrency benefit and would complicate the
  ordered, single-instance projection replay. Anything that does I/O belongs in the repository or
  event store, not in a projection handler.
- Handlers use `CommandHandler.ExecuteAsync`; there is no sync `Execute`, so a new handler can't
  reintroduce a blocking call.
