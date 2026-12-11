---
status: accepted
---

# The sign-in name lives in the `User` aggregate, not the credential store

A member's sign-in name must always be one of their currently linked RSNs, follows that RSN through a rename, and moves to another free RSN when it is unlinked or collides with another member's (issue #13). We record it in the `User` event stream (a sign-in-name-changed domain event carrying old name, new name, acting user and reason) rather than as a mutable column in `identity.auth_users`, because the rule is an invariant over the member's RSNs, which is what the aggregate guards: a rename or unlink raises the follow-on sign-in-name event in the same save, so the two can never disagree. The credential store keeps only the password, keyed by member id.

## Considered options

- **Keep the sign-in name in the credential store and update it from each RSN handler after saving** — rejected: two writes with no shared transaction, so a failure between them leaves a sign-in name pointing at an RSN the member no longer has, and the 30-day memory of previous sign-in names would need its own table.

## Consequences

- Uniqueness across members (ignoring case, spaces, underscores and hyphens) and the lookup of previous sign-in names for the "changed recently" login message come from a projection, so they are eventually consistent: two staff choosing the same name at the same instant could both succeed. Accepted, given a single API instance and a clan-sized membership.
- Login resolves a sign-in name to a member id through that projection, then checks the password in the credential store.
