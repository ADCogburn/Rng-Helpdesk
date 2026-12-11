import { describe, expect, it } from 'vitest'
import { canChangeSignInNameOf, validateSignInName } from './signInNameRules'

describe('validateSignInName', () => {
  it('accepts 3-24 letters, numbers, spaces, underscores, hyphens and full stops', () => {
    for (const ok of ['Wa t', 'Proto', 'pro_to.husky-1', '  abc  ', 'abcdefghijklmnopqrstuvwx'])
      expect(validateSignInName(ok)).toBeUndefined()
  })

  it('rejects empty, too short, too long and other characters', () => {
    for (const bad of ['', '   ', 'ab', 'abcdefghijklmnopqrstuvwxy', 'pro@to', 'naïve'])
      expect(validateSignInName(bad)).toBeTruthy()
  })
})

describe('canChangeSignInNameOf', () => {
  it('allows only members ranked strictly below the viewer', () => {
    expect(canChangeSignInNameOf('Administrator', 'Member')).toBe(true)
    expect(canChangeSignInNameOf('Owner', 'SuperAdministrator')).toBe(true)
    expect(canChangeSignInNameOf('Administrator', 'Administrator')).toBe(false)
    expect(canChangeSignInNameOf('SuperAdministrator', 'Owner')).toBe(false)
    expect(canChangeSignInNameOf(undefined, 'Member')).toBe(false)
  })
})
