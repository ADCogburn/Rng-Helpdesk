import ReactMarkdown from 'react-markdown'
import { Link } from 'react-router'
import { API_BASE } from '@/api/client'
import type { GuideNameItem } from '@/api/types'
import { parseItemPic } from '@/lib/itemPic'
import { resolveWikiLink, wikiLinksToMarkdown, wikiTarget } from '@/lib/wikiLinks'

/** What `[[ ]]` links resolve against; `onCreate` is set only for members who may create pages. */
export interface WikiContext {
  pages: GuideNameItem[]
  onCreate?: (name: string) => void
}

/**
 * Renders a guide's markdown. react-markdown never renders raw HTML (it shows it as text), the only images are item pictures, and
 * links to other pages on this site (`/guides/…`) stay in the app.
 */
export function Markdown({ children, wiki }: { children: string; wiki?: WikiContext }) {
  return (
    <div className="guide-prose [&_blockquote]:border-line [&_code]:bg-raised [&_pre]:bg-raised flex flex-col gap-3 [&_blockquote]:border-l-4 [&_blockquote]:pl-3 [&_code]:rounded [&_code]:px-1 [&_h1]:text-2xl [&_h1]:font-semibold [&_h2]:text-xl [&_h2]:font-semibold [&_h3]:text-lg [&_h3]:font-semibold [&_ol]:list-decimal [&_ol]:pl-6 [&_pre]:overflow-x-auto [&_pre]:rounded-md [&_pre]:p-3 [&_ul]:list-disc [&_ul]:pl-6">
      <ReactMarkdown
        components={{
          a: ({ href, children: label }) => {
            const target = wikiTarget(href)
            if (target !== null) {
              const page = wiki ? resolveWikiLink(target, wiki.pages) : undefined
              if (page)
                return (
                  <Link to={`/guides/${page.id}`} className="text-primary underline">
                    {label}
                  </Link>
                )
              // Missing or archived: red. Members who may create pages can click it to make the page.
              return wiki?.onCreate ? (
                <button
                  type="button"
                  className="text-danger cursor-pointer underline"
                  title={`"${target}" doesn't exist yet. Click to create it.`}
                  onClick={() => wiki.onCreate!(target)}
                >
                  {label}
                </button>
              ) : (
                <span className="text-danger underline" title={`"${target}" doesn't exist yet.`}>
                  {label}
                </span>
              )
            }
            return href?.startsWith('/') ? (
              <Link to={href} className="text-primary underline">
                {label}
              </Link>
            ) : (
              <a
                href={href}
                className="text-primary underline"
                target="_blank"
                rel="noreferrer noopener"
              >
                {label}
              </a>
            )
          },
          // Only the editor's item pictures render; any other image is dropped.
          img: ({ src, alt }) => {
            const itemId = parseItemPic(src)
            return itemId === null ? null : (
              <img
                src={`${API_BASE}/public/items/${itemId}/icon`}
                alt={alt ?? ''}
                className="inline-block h-8 w-auto align-middle"
              />
            )
          },
        }}
      >
        {wikiLinksToMarkdown(children)}
      </ReactMarkdown>
    </div>
  )
}
