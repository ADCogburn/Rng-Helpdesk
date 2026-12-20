import { describe, expect, it } from 'vitest'
import {
  openWikiLink,
  resolveWikiLink,
  suggestPages,
  wikiLinksToMarkdown,
  wikiTarget,
} from './wikiLinks'

const pages = [
  { id: 1, name: 'Kril', kind: 'Guide' as const },
  { id: 2, name: 'Door altar', kind: 'Concept' as const },
]

describe('wikiLinksToMarkdown', () => {
  it('rewrites plain and aliased links', () => {
    expect(wikiLinksToMarkdown('a [[Door altar]] b [[Kril|the boss]]')).toBe(
      'a [Door altar](/guides/wiki/Door%20altar) b [the boss](/guides/wiki/Kril)',
    )
  })
  it('leaves code alone', () => {
    expect(wikiLinksToMarkdown('`[[a]]` and ```\n[[b]]\n```')).toBe('`[[a]]` and ```\n[[b]]\n```')
  })
  it('round-trips the target', () => {
    expect(wikiTarget('/guides/wiki/Door%20altar')).toBe('Door altar')
    expect(wikiTarget('/guides/3')).toBeNull()
  })
})

describe('resolveWikiLink', () => {
  it('ignores case and finds concepts and guides', () => {
    expect(resolveWikiLink('DOOR ALTAR', pages)?.id).toBe(2)
    expect(resolveWikiLink('kril', pages)?.kind).toBe('Guide')
    expect(resolveWikiLink('missing', pages)).toBeUndefined()
  })
})

describe('editor helpers', () => {
  it('detects an open link at the cursor', () => {
    expect(openWikiLink('see [[do', 8)).toEqual({ start: 4, query: 'do' })
    expect(openWikiLink('see [[done]] x', 14)).toBeNull()
  })
  it('suggests guides and concepts, prefix matches first', () => {
    expect(suggestPages('k', pages).map((p) => p.name)).toEqual(['Kril'])
    expect(suggestPages('r', pages).map((p) => p.name)).toEqual(['Door altar', 'Kril'])
    expect(suggestPages('door', pages).map((p) => p.name)).toEqual(['Door altar'])
  })
})
