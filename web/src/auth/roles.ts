import type { AppRole } from '@/api/types'

/** Lowest to highest authority. The four admin tiers have the same access; only this order differs. */
export const ROLE_ORDER: readonly AppRole[] = [
  'Member',
  'Administrator',
  'Onyx',
  'Zenyte',
  'DeputyOwner',
  'Owner',
  'SiteAdministrator',
]

/** Roles that open the admin console. */
export const ADMIN_ROLES: readonly AppRole[] = ROLE_ORDER.filter((r) => r !== 'Member')

/** Staff ranks the Owner can assign to a member (Site Administrator is hidden and never offered). */
export const ASSIGNABLE_ROLES: readonly AppRole[] = [
  'Administrator',
  'Onyx',
  'Zenyte',
  'DeputyOwner',
]

/** Owner and the hidden Site Administrator share Owner-level access. */
export const hasOwnerAccess = (role: AppRole | undefined | null) =>
  role === 'Owner' || role === 'SiteAdministrator'

/**
 * True when the viewer ranks strictly above the target. Staff manage the sign-in name and
 * password of members ranked below them only, never their own or a peer's.
 */
export function outranks(viewer: AppRole | undefined, target: AppRole): boolean {
  return !!viewer && ROLE_ORDER.indexOf(viewer) > ROLE_ORDER.indexOf(target)
}
