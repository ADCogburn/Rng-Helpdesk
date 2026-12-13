---
status: accepted
---

# Postgres persistence layer

The event store, user repository, rank thresholds, credentials and projection checkpoints are
persisted in Postgres. What is wired and how to run it is in `AGENTS.md` ("Runtime reality") and
`docs/dev/local-setup.md`; this records only the choices that are not obvious from the code.

## Decisions

- **Event append concurrency is the unique constraint, not a lock.** `PostgresEventStore` inserts
  optimistically against the unique (`StreamType`, `StreamId`, `StreamVersion`) key and translates a
  unique violation into a concurrency-conflict exception. Do not add `SELECT ... FOR UPDATE`.
- **`StreamId` is `bigint`.** Domain ids are `ulong` Discord snowflakes, which exceed
  `int.MaxValue`; an `int` column would silently truncate them.
- **`ProjectionRunner` isolates failures per projection.** Each projection's handling of an event is
  wrapped separately, so one broken handler cannot abort replay for the others. The cost is in
  `AGENTS.md`: the checkpoint still advances, so a poison event is missed by that projection for good.
- **No generalized actor/identity model.** The identity schema holds only what `ICredentialStore`
  needs (`identity.auth_users`). Do not add an `actor_user_links` table or other multi-auth scaffolding
  until a second sign-in method (e.g. Discord OAuth) is real scope.
- **Migrations are applied by hand**, never at runtime (see `AGENTS.md`).
