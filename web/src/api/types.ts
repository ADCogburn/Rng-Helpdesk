// Mirrors the API contract in docs/ui/PLAN.md. Discord/user ids are strings on the wire
// (they exceed Number.MAX_SAFE_INTEGER), enums serialize as strings.

export type AppRole =
  'Member' | 'Administrator' | 'Onyx' | 'Zenyte' | 'DeputyOwner' | 'Owner' | 'SiteAdministrator'

/**
 * A rank as the API sends it. A point rank has a stable numeric `id` and an editable `name`; a
 * staff rank has `id: null` and one of the fixed names in STAFF_RANKS.
 */
export interface Rank {
  id: number | null
  name: string
  /** Preset icon name for a point rank (see lib/rankIcons); absent or null shows the gem. */
  icon?: string | null
}

/** Staff ranks, lowest to highest. */
export const STAFF_RANKS = ['Administrator', 'Onyx', 'Zenyte', 'DeputyOwner', 'Owner'] as const

export interface DiscordAccount {
  discordId: string
  username: string
}

export interface RunescapeAccount {
  username: string
}

// --- auth ---
export interface LoginRequest {
  username: string
  password: string
}
export interface LoginResponse {
  token: string
  mustChangePassword: boolean
}
export interface ChangePasswordRequest {
  currentPassword: string
  newPassword: string
}
/** The signed-in member's own sign-in name (`GET /auth/sign-in-name`). Private. */
export interface SignInNameResponse {
  signInName: string
}
export interface ChangeSignInNameRequest {
  currentPassword: string
  newSignInName: string
}
export interface SignInNameChange {
  oldSignInName: string
  newSignInName: string
  changedByUserId: string
  changedByName: string | null
  changedAt: string
}
/** A member's sign-in name and its changes, newest first (`GET /admin/{id}/sign-in-name`). */
export interface MemberSignInNameResponse {
  userId: string
  signInName: string
  history: SignInNameChange[]
}

// --- users ---
export interface GetUserResponse {
  id: string
  appRole: AppRole
  clanPoints: number
  rank: Rank
  isActive: boolean
  dateCreated: string
  discordAccount: DiscordAccount
  runescapeAccounts: RunescapeAccount[]
}
export interface GetUsersResponse {
  totalCount: number
  users: GetUserResponse[]
}
export interface GetUsersByHistoricalRsnResponse {
  users: GetUserResponse[]
}

export interface LifecycleHistoryItem {
  action: string
  occurredAt: string
}
export interface UserLifecycleResponse {
  userId: string
  history: LifecycleHistoryItem[]
}

export interface AdjustPointsRequest {
  points: number
  reason: string
}
export interface PointHistoryEvent {
  delta: number
  reason: string
  occurredAt: string
  rankBefore?: Rank | null
  rankAfter?: Rank | null
}
export interface PointHistoryResponse {
  userId: string
  totalEventCount: number
  events: PointHistoryEvent[]
}

export interface RunescapeAccountsResponse {
  accounts: RunescapeAccount[]
}
export interface RunescapeAccountHistoryItem {
  changeType: string
  username?: string | null
  oldUsername?: string | null
  newUsername?: string | null
  occurredAt: string
}
export interface RunescapeAccountHistoryResponse {
  history: RunescapeAccountHistoryItem[]
}
export interface RunescapeUsernameRequest {
  username: string
}
export interface RenameRunescapeAccountRequest {
  oldUsername: string
  newUsername: string
}

// --- admin ---
export interface CreateUserRequest {
  discordAccount: DiscordAccount
  runescapeAccounts: RunescapeAccount[]
}
export interface CreateUserResponse {
  userId: string
  username: string
  temporaryPassword: string
}

/** A member's new temporary password after a staff reset. Shown once. */
export interface ResetMemberPasswordResponse {
  /** Set only when the Discord DM failed; shown to staff once. */
  temporaryPassword: string | null
  signInName: string
  directMessageSent: boolean
}

// --- rank thresholds ---
export interface RankThreshold {
  rank: Rank
  pointsRequired: number
}
/** Admin view: staff ranks carry a threshold too, as a promotion guide only. */
export interface AdminRankThreshold {
  rank: Rank
  pointsRequired: number
}
export interface RankThresholdsResponse {
  thresholds: AdminRankThreshold[]
}
export interface UpdateRankThresholdRequest {
  pointsRequired: number
}
export interface AddPointRankRequest {
  name: string
  pointsRequired: number
}
export interface RenamePointRankRequest {
  name: string
}

// --- public ---
export interface RankDistributionItem {
  rank: Rank
  count: number
}
export interface PublicOverviewResponse {
  activeMemberCount: number
  totalClanPoints: number
  rankDistribution: RankDistributionItem[]
}
export interface PublicRanksResponse {
  ranks: RankThreshold[]
}
export interface BigDrop {
  runescapeUsername: string
  /** Null when the RSN is no longer linked to an active member. */
  rank: Rank | null
  itemId: number
  itemName: string
  quantity: number
  priceEach: number
  source: string | null
  recordedUtc: string
  /** True when the icon is stored and served by `/public/items/{itemId}/icon`. */
  hasIcon: boolean
}
export interface PublicBigDropsResponse {
  drops: BigDrop[]
}

export interface PublicLootHiscoresResponse {
  /** First instant (UTC) of the month the entries cover. */
  monthStartUtc: string
  entries: BigDrop[]
}

export interface PublicTopKiller {
  name: string
  /** A path under the API (starts with `/`) or an absolute wiki URL. */
  imageUrl: string
  deaths: number
}
export interface PublicDeathHiscore {
  runescapeUsername: string
  rank: Rank | null
  deaths: number
  topKiller: PublicTopKiller | null
}
export interface PublicClogHiscore {
  runescapeUsername: string
  rank: Rank | null
  itemId: number
  itemName: string
  /** Share of players (%) who have the item; lower is rarer. */
  completionPercent: number
  source: string | null
  recordedUtc: string
  hasIcon: boolean
}
export interface PublicClogHiscoresResponse {
  /** First instant (UTC) of the month the entries cover. */
  monthStartUtc: string
  entries: PublicClogHiscore[]
}
export interface PublicDeathHiscoresResponse {
  /** First instant (UTC) of the month the entries cover. */
  monthStartUtc: string
  entries: PublicDeathHiscore[]
}

// --- events ---
export type EventCategory = 'XpRace' | 'Skilling' | 'Bossing'
export type EventStatus = 'Upcoming' | 'Live' | 'Finalizing' | 'Completed' | 'Cancelled'
export interface EventPoints {
  participation: number
  third: number
  second: number
  first: number
}
export interface EventView {
  id: number
  name: string
  description: string
  category: EventCategory
  startUtc: string
  endUtc: string
  metrics: string[]
  targetAmount: number | null
  autoEnroll: boolean
  minimumGain: number
  points: EventPoints
  status: EventStatus
  participantCount: number
  enrolled: boolean
  /** Why the last push to Wise Old Man failed, while it keeps failing. */
  womWarning: string | null
}
export interface EventParticipant {
  userId: string
  rsn: string | null
  gain: number | null
  place: number | null
  pointsAwarded: number
}
export interface EventDetailResponse {
  event: EventView
  participants: EventParticipant[]
}
export interface GetEventsResponse {
  events: EventView[]
}
export interface SaveEventRequest {
  name: string
  description: string
  category: EventCategory
  startUtc: string
  endUtc: string
  metrics: string[]
  targetAmount: number | null
  autoEnroll: boolean
  minimumGain: number | null
  points: EventPoints
}
export interface PublicEventStanding {
  place: number
  rsn: string
  gain: number
}
export interface PublicCurrentEvent {
  id: number
  name: string
  category: EventCategory
  metrics: string[]
  targetAmount: number | null
  startUtc: string
  endUtc: string
  standings: PublicEventStanding[]
}
export interface PublicCurrentEventResponse {
  event: PublicCurrentEvent | null
}

// --- guides ---
export interface GuideItemMatch {
  id: number
  name: string
  /** True for a name an editor taught, not a wiki item name. */
  linked?: boolean
}
export interface GuideItemSearchResponse {
  items: GuideItemMatch[]
}
export type GuidePageKind = 'Guide' | 'Concept'
export interface GuideNameItem {
  id: number
  name: string
  kind: GuidePageKind
}
export interface GuideNamesResponse {
  pages: GuideNameItem[]
}
export interface GuideRef {
  id: number
  name: string
  locked: boolean
}
export interface GuideSectionView {
  id: number
  name: string
  guides: GuideRef[]
}
export interface GuidesResponse {
  sections: GuideSectionView[]
  archived: GuideRef[]
  canEdit: boolean
  canAdmin: boolean
  minimumRankName: string
  displayName: string
  displayNameOptions: string[]
}
export interface GuidePageResponse {
  id: number
  name: string
  kind: GuidePageKind
  sectionId: number | null
  sectionName: string | null
  locked: boolean
  archived: boolean
  version: number
  body: string
  author: string
  editedUtc: string
  canEdit: boolean
  canAdmin: boolean
  linkedFrom: GuideRef[]
}
export interface GuideVersionItem {
  version: number
  author: string
  summary: string | null
  createdUtc: string
}
export interface GuideSettingsResponse {
  minimumRankId: number | null
  minimumRankName: string
}
export interface CreateGuidePageRequest {
  name: string
  kind: GuidePageKind
  sectionId: number | null
  body: string
  summary?: string
}
export interface SaveGuidePageRequest {
  baseVersion: number
  body: string
  sectionId: number | null
  summary?: string
}
