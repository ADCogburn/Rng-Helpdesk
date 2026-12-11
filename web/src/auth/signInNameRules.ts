import type { AppRole } from '@/api/types'

/** Mirrors RngHelpdesk.Infrastructure/Security/SignInNameRules.cs. */
export const SIGN_IN_NAME_MIN = 3
export const SIGN_IN_NAME_MAX = 24
const ALLOWED = /^[A-Za-z0-9 _.-]+$/

export const SIGN_IN_NAME_HINT = `${SIGN_IN_NAME_MIN}–${SIGN_IN_NAME_MAX} letters, numbers, spaces, underscores, hyphens or full stops.`

/** Error message for a new sign-in name, or undefined when it's valid. */
export function validateSignInName(raw: string): string | undefined {
  const name = raw.trim()
  if (!name) return 'Enter a sign-in name.'
  if (name.length < SIGN_IN_NAME_MIN || name.length > SIGN_IN_NAME_MAX)
    return `Use ${SIGN_IN_NAME_MIN}–${SIGN_IN_NAME_MAX} characters.`
  if (!ALLOWED.test(name))
    return 'Use only letters, numbers, spaces, underscores, hyphens or full stops.'
  return undefined
}

const ROLE_ORDER: readonly AppRole[] = ['Member', 'Administrator', 'SuperAdministrator', 'Owner']

/** Staff can change the sign-in name of members ranked strictly below them (never their own here). */
export function canChangeSignInNameOf(viewer: AppRole | undefined, target: AppRole): boolean {
  return !!viewer && ROLE_ORDER.indexOf(viewer) > ROLE_ORDER.indexOf(target)
}
