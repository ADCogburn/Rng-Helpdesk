/** The one image form guides allow: `![Item name](/public/items/{itemId}/icon)`. */
const ITEM_PIC = /^\/public\/items\/(\d{1,9})\/icon$/

/** The item id when `src` is an item picture path, else null. */
export function parseItemPic(src: string | undefined): number | null {
  const m = src ? ITEM_PIC.exec(src) : null
  return m ? Number(m[1]) : null
}

/** The markdown to insert for an item. Brackets in the name would break the alt text. */
export function itemPicMarkdown(item: { id: number; name: string }): string {
  return `![${item.name.replace(/[[\]]/g, '')}](/public/items/${item.id}/icon)`
}

/** Fewest letters after the colon before item suggestions open, so "Note: ..." never triggers them. */
export const ITEM_QUERY_MIN = 2
const ITEM_QUERY_MAX = 50

/**
 * The `:name` the cursor is right after, or null. The colon must start a word (so `Note:` and times
 * like `10:30` never match) and be followed at once by a letter; spaces are allowed inside the name.
 */
export function openItemQuery(
  text: string,
  cursor: number,
): { start: number; query: string } | null {
  const line = text.slice(text.lastIndexOf('\n', cursor - 1) + 1, cursor)
  const colon = line.lastIndexOf(':')
  if (colon < 0 || (colon > 0 && !/\s|\(/.test(line[colon - 1]!))) return null
  const query = line.slice(colon + 1)
  if (query.length > ITEM_QUERY_MAX || !/^[A-Za-z]/.test(query) || /[[\]():]/.test(query))
    return null
  if (query.replace(/\s/g, '').length < ITEM_QUERY_MIN) return null
  return { start: cursor - line.length + colon, query }
}

/** What an accepted suggestion becomes: the full name, then its picture. */
export function itemSuggestionMarkdown(item: { id: number; name: string }): string {
  return `${item.name} ${itemPicMarkdown(item)}`
}
