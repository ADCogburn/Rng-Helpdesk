import { ApiError } from '@/api/errors'

export type LoginFailure = 'credentials' | 'deactivated' | 'renamed' | 'rateLimited' | 'network' | 'server'

export function classifyLoginError(error: unknown): LoginFailure {
  if (error instanceof ApiError) {
    if (error.status === 0) return 'network'
    if (error.status === 403) return 'deactivated'
    // 410: right password for a member who changed this sign-in name in the last 30 days.
    if (error.status === 410) return 'renamed'
    if (error.status === 429) return 'rateLimited'
    if (error.status >= 500) return 'server'
    return 'credentials'
  }
  return 'network'
}

export const loginFailureMessage: Record<LoginFailure, string> = {
  credentials: 'Incorrect sign-in name or password.',
  deactivated: 'This account is deactivated. Contact a clan administrator.',
  renamed: 'This sign-in name has been changed recently, please try the new one.',
  rateLimited: 'Too many sign-in attempts. Try again in a minute.',
  network: 'Could not reach the server. Check your connection and try again.',
  server: 'The server ran into a problem. Please try again in a moment.',
}
