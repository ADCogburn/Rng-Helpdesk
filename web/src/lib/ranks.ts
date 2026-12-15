import { POINT_RANKS, type AppRole, type Rank } from '@/api/types'
import { ADMIN_ROLES } from '@/auth/roles'

/** Rank colour tokens; each is defined as `--color-rank-<name>` in index.css. */
export const RANK_COLORS: Record<Rank, string> = {
  Bronze: '#a8703a',
  Iron: '#8a8d91',
  Steel: '#b4bcc6',
  Mithril: '#5a64b8',
  Adamant: '#4f8a5b',
  Rune: '#4fb3c7',
  Dragon: '#c0392b',
  Sapphire: '#2f6fd6',
  Emerald: '#2ea86b',
  Ruby: '#c21f4a',
  Diamond: '#cfe8f5',
  Dragonstone: '#a35bd6',
  Administrator: '#a8703a',
  Onyx: '#2b2b2b',
  Zenyte: '#f0a33a',
  DeputyOwner: '#c3c9d2',
  Owner: '#d4a84b',
}

export function rankColorVar(rank: Rank): string {
  return `var(--color-rank-${rank.toLowerCase()})`
}

export function isPointRank(rank: Rank): boolean {
  return (POINT_RANKS as readonly string[]).includes(rank)
}

/** Administrator, Deputy Owner and Owner are bronze, silver and gold keys; the rest are gems. */
export type RankIconKind = 'key' | 'gem'

export function rankIconKind(rank: Rank): RankIconKind {
  return rank === 'Administrator' || rank === 'DeputyOwner' || rank === 'Owner' ? 'key' : 'gem'
}

/** "DeputyOwner" -> "Deputy Owner" */
export function rankLabel(rank: Rank): string {
  return rank.replace(/([a-z])([A-Z])/g, '$1 $2')
}

export function isAdminRole(role: AppRole | undefined | null): boolean {
  return !!role && ADMIN_ROLES.includes(role)
}

/** The Site Administrator is hidden, so it is always labelled Administrator. */
export function roleLabel(role: AppRole): string {
  if (role === 'SiteAdministrator') return 'Administrator'
  return role.replace(/([a-z])([A-Z])/g, '$1 $2')
}
