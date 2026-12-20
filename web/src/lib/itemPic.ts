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
