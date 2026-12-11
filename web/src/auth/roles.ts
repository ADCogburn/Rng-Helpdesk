import type { AppRole } from '@/api/types'

const ROLE_ORDER: readonly AppRole[] = ['Member', 'Administrator', 'SuperAdministrator', 'Owner']

/**
 * True when the viewer ranks strictly above the target. Staff manage the sign-in name and
 * password of members ranked below them only, never their own or a peer's.
 */
export function outranks(viewer: AppRole | undefined, target: AppRole): boolean {
  return !!viewer && ROLE_ORDER.indexOf(viewer) > ROLE_ORDER.indexOf(target)
}
