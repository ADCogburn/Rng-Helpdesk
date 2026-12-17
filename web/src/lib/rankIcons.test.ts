import { describe, expect, it } from 'vitest'
import { Gem, Sword } from 'lucide-react'
import { presetIcon } from './rankIcons'

describe('presetIcon', () => {
  it('maps a known name to its icon', () => expect(presetIcon('Sword')).toBe(Sword))
  it('falls back to the gem for none or unknown names', () => {
    expect(presetIcon(null)).toBe(Gem)
    expect(presetIcon(undefined)).toBe(Gem)
    expect(presetIcon('Nope')).toBe(Gem)
  })
})
