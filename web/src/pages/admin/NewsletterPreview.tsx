import type { ReactNode } from 'react'

/** Bold spans (**text**), the one inline style the newsletter text uses. */
function inline(text: string): ReactNode[] {
  return text.split(/\*\*(.+?)\*\*/g).map((part, i) => (i % 2 === 1 ? <b key={i}>{part}</b> : part))
}

/**
 * A small preview of how Discord shows the markdown: headings, bullet and numbered lists, bold. Built from elements,
 * never raw HTML, so nothing typed in the editor can inject markup.
 */
export function NewsletterPreview({ title, body }: { title: string; body: string }) {
  return (
    <div className="bg-raised border-line rounded-lg border p-4">
      <div className="mb-2 text-sm font-semibold">
        RNG Helpdesk <span className="text-muted font-normal">BOT · news channel</span>
      </div>
      <div className="border-primary bg-surface max-w-xl space-y-1 rounded border-l-4 px-4 py-3 text-sm">
        <h4 className="text-base font-semibold">{title}</h4>
        {body.split('\n').map((line, i) => {
          if (line.startsWith('### '))
            return (
              <h3 key={i} className="pt-2 text-sm font-bold">
                {inline(line.slice(4))}
              </h3>
            )
          if (line.startsWith('## '))
            return (
              <h2 key={i} className="pt-2 text-base font-bold">
                {inline(line.slice(3))}
              </h2>
            )
          if (line.startsWith('# '))
            return (
              <h1 key={i} className="pt-2 text-lg font-bold">
                {inline(line.slice(2))}
              </h1>
            )
          if (/^[-*] /.test(line)) return <div key={i}>• {inline(line.slice(2))}</div>
          if (line.trim() === '') return <div key={i} className="h-2" />
          return <div key={i}>{inline(line)}</div>
        })}
      </div>
    </div>
  )
}
