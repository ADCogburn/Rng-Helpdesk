# RngHelpdesk

Tracks the members of a RuneScape clan's Discord community: who they are on Discord, which RSNs they play under, and the clan points that decide their rank.

## Language

### Members

**Member**:
A person in the clan, identified by their Discord account, who can have RSNs linked and earn clan points.
_Avoid_: User, player

**Deactivated member**:
A member no longer in the clan, whether they left or were removed, whose clan points, RSNs and history are kept; reactivating them restores all of it.
_Avoid_: Deleted, banned, removed member

**Sign-in name**:
The name a member types to sign in to the app. It is private, seen only by the member and staff, and need not match any RSN or the Discord username. No two members, deactivated ones included, can hold sign-in names that differ only in case. A member can change their own; staff can change it for members of a lower rank.
_Avoid_: Username, login, handle

**Password reset**:
Staff replacing the password of a member ranked below them with a temporary one, which the member must change the next time they sign in. It is the way back in for a member who has forgotten their password; their sign-in name stays the same. A member who still knows their password changes it themselves instead.
_Avoid_: Forgot password, password recovery

**Display name**:
The RSN a member chooses to be shown as wherever the app names them, such as the byline of a guide they wrote; always one of their linked RSNs.
_Avoid_: Preferred name, nickname

### RSNs

**RSN**:
A RuneScape account a member plays under, known by its in-game name; a member can have several. An RSN keeps its identity across a rename, even though its name is all that's stored.
_Avoid_: RuneScape account, username, character, alt

**Link**:
To record that an RSN belongs to a member; the reverse is **Unlink**.
_Avoid_: Add, remove, delink

**Rename**:
To record that a linked RSN changed its in-game name, keeping it the same RSN rather than unlinking one and linking another.

### Clan points

**Clan points**:
The running total a member earns for clan activity, adjusted up or down by staff with a stated reason; "points" is fine as shorthand.
_Avoid_: Score, XP, CP

### Guides

**Guide**:
A page of the members-only Guides wiki that sits in exactly one section and is listed and searchable by title.
_Avoid_: Article, post

**Concept**:
A page of the Guides wiki that belongs to no section and is neither listed nor searched; guides link to it for a shared explanation.
_Avoid_: Glossary entry, definition

**Section**:
A group of guides, shown as a button on the Guides page; staff add, rename and reorder them, and only an empty one can be deleted.
_Avoid_: Category, folder

### Ranks

**Rank**:
The standing a member holds in the clan: either a point rank or a staff rank.
_Avoid_: Role, app role, tier

**Point rank**:
A rank earned by reaching its rank threshold in clan points. Each has a stable id and an editable name, stored in the database, and ranks order by their points. Seeded as Bronze, Iron, Steel, Mithril, Adamant, Rune, Dragon, Sapphire, Emerald, Ruby, Diamond, Dragonstone (ids 1 to 12); Dragonstone is the top. No two point ranks share a threshold, and the lowest stays at 0. Only the Owner and Site Administrator add, rename or delete point ranks, and a new one can sit anywhere on the ladder. The lowest cannot be deleted; when a rank is deleted its members hold the next lower rank. Names are unique ignoring case and never a staff rank name. Changes apply at once.

**Staff rank**:
A rank assigned to run the clan, never earned, that overrides the member's point rank. From lowest to highest: Administrator (bronze key), Onyx, Zenyte, Deputy Owner (silver key), Owner (gold key). Every staff rank gives the member **admin** status. Only the Owner assigns them. Staff keep earning clan points, and a member who loses a staff rank shows the point rank their points give them.
_Avoid_: SuperAdministrator, admin role

**Admin**:
A status, not a rank: held by every member with a staff rank. The four tiers from Administrator to Deputy Owner have identical access to the admin console and differ only in who outranks whom; the Owner and Site Administrator can additionally assign staff ranks, manage rank thresholds and manage Dink.

**Site Administrator**:
A hidden role with the same access as the Owner, shown to everyone, in every view, as an Administrator and never by its own name. Only a Site Administrator can see it, assign it or remove it; the Owner cannot. It is for the site's maintainers, not a clan rank.
_Avoid_: Super admin

**Rank threshold**:
The number of clan points tied to a rank. For a point rank it is what a member needs to hold it. A staff rank has one too, but points never grant it: it is only a guide for when a member is ready for promotion. Only the Owner and Site Administrator can view or change thresholds, add, rename or delete point ranks, and manage Dink; other admins keep user management. Staff-rank guides are independent of point-rank thresholds.

### Newsletter

**Newsletter**:
The clan's post for one calendar month (UTC), written as markdown. A draft is created automatically after the month ends from that month's completed events and highlights (top clogs, loot and deaths); the Owner or a Site Administrator edits it and submits it, which posts it to Discord. Once posted it is read-only. There is one per month.
_Avoid_: Blog post, announcement
