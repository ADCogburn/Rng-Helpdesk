import type { GuideNameItem } from '@/api/types'

/** Where a `[[ ]]` link points inside the rendered markdown; the page decides blue or red. */
export const WIKI_HREF = '/guides/wiki/'

// Same rule as RngHelpdesk.Contracts GuideLinks: code is skipped, links are [[Name]] or [[Name|text]].
const WIKI_LINK = /```[\s\S]*?```|`[^`\n]*`|\[\[([^[\]|\r\n]+)(?:\|([^[\]\r\n]*))?\]\]/g

/** Rewrites `[[Name|text]]` into a markdown link to {@link WIKI_HREF}; code is left alone. */
export function wikiLinksToMarkdown(body: string): string {
  return body.replace(WIKI_LINK, (whole, name?: string, text?: string) => {
    if (name === undefined) return whole
    const shown = (text?.trim() || name.trim()).replace(/[\\[\]]/g, '')
    return `[${shown}](${WIKI_HREF}${encodeURIComponent(name.trim())})`
  })
}

/** The target name from a rewritten href, or null for any other link. */
export function wikiTarget(href: string | undefined): string | null {
  if (!href?.startsWith(WIKI_HREF)) return null
  try {
    return decodeURIComponent(href.slice(WIKI_HREF.length))
  } catch {
    return null
  }
}

/** The live page a link name points at (ignoring case), if any. */
export function resolveWikiLink(name: string, pages: GuideNameItem[]): GuideNameItem | undefined {
  const key = name.trim().toLowerCase()
  return pages.find((p) => p.name.toLowerCase() === key)
}

/** The `[[` the cursor is inside and what has been typed after it, or null. */
export function openWikiLink(
  text: string,
  cursor: number,
): { start: number; query: string } | null {
  const before = text.slice(0, cursor)
  const m = /\[\[([^[\]|\n]*)$/.exec(before)
  return m ? { start: m.index, query: m[1] ?? '' } : null
}

/** Pages whose name contains the query, name matches starting with it first. */
export function suggestPages(query: string, pages: GuideNameItem[], limit = 8): GuideNameItem[] {
  const q = query.trim().toLowerCase()
  const hits = pages.filter((p) => p.name.toLowerCase().includes(q))
  hits.sort(
    (a, b) =>
      Number(b.name.toLowerCase().startsWith(q)) - Number(a.name.toLowerCase().startsWith(q)) ||
      a.name.localeCompare(b.name),
  )
  return hits.slice(0, limit)
}
