import { describe, expect, it } from 'vitest'
import { emptyDraft, hasErrors, toRequest, validateDraft } from './eventForm'

describe('event draft', () => {
  it('starts with the server defaults and asks for the required fields', () => {
    const d = emptyDraft()
    expect(d.autoEnroll).toBe(true)
    expect(d.points).toEqual({ participation: '10', third: '10', second: '20', first: '30' })
    expect(Object.keys(validateDraft(d)).sort()).toEqual(['end', 'metrics', 'name', 'start'])
  })

  it('rejects an end before the start and builds a request', () => {
    const d = { ...emptyDraft(), name: ' Race ', metrics: 'Woodcutting, Fishing', target: '1000' }
    d.start = '2027-01-02T10:00'
    d.end = '2027-01-01T10:00'
    expect(validateDraft(d).end).toBeDefined()
    d.end = '2027-01-03T10:00'
    expect(hasErrors(validateDraft(d))).toBe(false)
    const r = toRequest(d)
    expect(r).toMatchObject({
      name: 'Race',
      metrics: ['Woodcutting', 'Fishing'],
      targetAmount: 1000,
    })
  })
})
