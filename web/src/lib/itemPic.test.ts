import { describe, expect, it } from 'vitest'
import { itemPicMarkdown, parseItemPic } from './itemPic'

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
})
