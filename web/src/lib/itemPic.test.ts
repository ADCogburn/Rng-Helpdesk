import { describe, expect, it } from 'vitest'
import { itemPicMarkdown, itemSuggestionMarkdown, openItemQuery, parseItemPic } from './itemPic'

describe('itemPic', () => {
  it('accepts only the item icon path', () => {
    expect(parseItemPic('/public/items/4587/icon')).toBe(4587)
    expect(parseItemPic('https://evil.example/x.png')).toBeNull()
    expect(parseItemPic('/public/items/4587/icon?x=1')).toBeNull()
    expect(parseItemPic(undefined)).toBeNull()
  })

  it('builds markdown that parses back', () => {
    const md = itemPicMarkdown({ id: 4587, name: 'Dragon [scimitar]' })
    expect(md).toBe('![Dragon scimitar](/public/items/4587/icon)')
  })

  it('opens a query only for a word-start colon plus two letters', () => {
    const at = (t: string) => openItemQuery(t, t.length)
    expect(at('see :dha')).toEqual({ start: 4, query: 'dha' })
    expect(at(':Dharoks Great')).toEqual({ start: 0, query: 'Dharoks Great' })
    expect(at('Note: dha')).toBeNull()
    expect(at('at 10:30')).toBeNull()
    expect(at('see :d')).toBeNull()
    expect(at('see : dha')).toBeNull()
    expect(at('line\n:whi')).toEqual({ start: 5, query: 'whi' })
    expect(at(':whip\nnext')).toBeNull()
  })

  it('keeps the name beside the picture', () => {
    expect(itemSuggestionMarkdown({ id: 1, name: 'Whip' })).toBe(
      'Whip ![Whip](/public/items/1/icon)',
    )
  })
})
