import ReactMarkdown from 'react-markdown'
import { Link } from 'react-router'

/**
 * Renders a guide's markdown. react-markdown never renders raw HTML (it shows it as text), and
 * links to other pages on this site (`/guides/…`) stay in the app.
 */
export function Markdown({ children }: { children: string }) {
  return (
    <div className="guide-prose [&_blockquote]:border-line [&_code]:bg-raised [&_pre]:bg-raised flex flex-col gap-3 [&_blockquote]:border-l-4 [&_blockquote]:pl-3 [&_code]:rounded [&_code]:px-1 [&_h1]:text-2xl [&_h1]:font-semibold [&_h2]:text-xl [&_h2]:font-semibold [&_h3]:text-lg [&_h3]:font-semibold [&_ol]:list-decimal [&_ol]:pl-6 [&_pre]:overflow-x-auto [&_pre]:rounded-md [&_pre]:p-3 [&_ul]:list-disc [&_ul]:pl-6">
      <ReactMarkdown
        components={{
          a: ({ href, children: label }) =>
            href?.startsWith('/') ? (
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
            ),
          img: () => null,
        }}
      >
        {children}
      </ReactMarkdown>
    </div>
  )
}
