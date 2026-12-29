import { describe, expect, it } from 'vitest'
import { ApiError } from '@/api/errors'
import { classifyLoginError } from './loginError'

const apiError = (status: number) => new ApiError(status, 'x')

describe('classifyLoginError', () => {
  it.each([
    [401, 'credentials'],
    [400, 'credentials'],
    [403, 'deactivated'],
    [429, 'rateLimited'],
    [500, 'server'],
    [0, 'network'],
  ] as const)('maps status %i to %s', (status, expected) => {
    expect(classifyLoginError(apiError(status))).toBe(expected)
  })

  it('treats non-API errors as network failures', () => {
    expect(classifyLoginError(new Error('boom'))).toBe('network')
  })
})
