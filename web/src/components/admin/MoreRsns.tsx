import { useId } from 'react'

/** "+N more" label whose tooltip lists the other RSNs on hover and keyboard focus. */
export function MoreRsns({ rsns }: { rsns: string[] }) {
  const id = useId()
  if (rsns.length === 0) return null
  return (
    <span className="group relative ml-2 inline-block">
      <span
        tabIndex={0}
        aria-describedby={id}
        onClick={(e) => e.stopPropagation()}
        onKeyDown={(e) => e.stopPropagation()}
        className="text-muted focus-visible:ring-primary cursor-help rounded text-xs focus-visible:ring-2 focus-visible:outline-none"
      >
        +{rsns.length} more
      </span>
      <ul
        id={id}
        role="tooltip"
        className="bg-surface text-foreground border-border pointer-events-none absolute top-full left-0 z-20 mt-1 hidden rounded-md border px-2 py-1 text-xs font-normal whitespace-nowrap shadow-lg group-focus-within:block group-hover:block"
      >
        {rsns.map((r) => (
          <li key={r}>{r}</li>
        ))}
      </ul>
    </span>
  )
}
