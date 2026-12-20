import type { ReactNode } from 'react'

/** One stacked board inside the Highlights section: a short heading, a one-line description, then its entries. */
export function HighlightBoard({
  id,
  title,
  description,
  children,
}: {
  id: string
  title: string
  description: string
  children: ReactNode
}) {
  return (
    <div id={id} className="scroll-mt-20 py-6">
      <div className="mb-6 text-center">
        <h3 className="text-xl font-bold sm:text-2xl">{title}</h3>
        <p className="text-muted mt-1 text-sm">{description}</p>
      </div>
      {children}
    </div>
  )
}
