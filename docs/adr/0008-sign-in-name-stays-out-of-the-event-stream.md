---
status: accepted
---

# The sign-in name stays in the credential store, out of the event stream

Members and staff can now change a member's sign-in name (issue #13), and staff can see each member's history of sign-in names. Unlike a rank change, which appends an `IApplicationEvent` to the `User` stream, a sign-in name change is written only to `identity`: `auth_users.username` is updated and a row (member, old name, when, who changed it) is added to a table of previous sign-in names, in one EF transaction. The sign-in name is private (half of a member's login) and is an authentication detail rather than part of the member's clan identity, so keeping it out of the stream that every projection replays keeps it private by construction, and the single transaction means the name and its history can never disagree.

## Considered options

- **Append an application event as role changes do, and also update `auth_users`** — rejected: two writes with no shared transaction, and a private value would sit in a stream that every projection reads, where any future projection or history view could expose it.

## Consequences

- The member's event-sourced history does not show sign-in name changes; staff see them from the previous-sign-in-names table instead.
- The same table answers the login page's "changed recently" check (old name, correct password, change within 30 days, name not held by anyone now).
