import { useId, useState, type KeyboardEvent } from 'react'
import { X } from 'lucide-react'
import { cn } from '@/lib/cn'
import { fieldClass } from './fieldStyles'

export interface MultiSelectProps {
  id?: string
  /** Picked entries, in pick order. May hold entries missing from `options`; they still show. */
  value: string[]
  options: readonly string[]
  onChange: (value: string[]) => void
  disabled?: boolean
  invalid?: boolean
  placeholder?: string
  'aria-describedby'?: string
}

/** Search-as-you-type multi-select; picks show as removable pills inside the box. */
export function MultiSelect({
  id,
  value,
  options,
  onChange,
  disabled,
  invalid,
  placeholder = 'Search…',
  'aria-describedby': describedBy,
}: MultiSelectProps) {
  const listId = useId()
  const [query, setQuery] = useState('')
  const [open, setOpen] = useState(false)
  const [active, setActive] = useState(0)

  const q = query.trim().toLowerCase()
  const picked = new Set(value.map((v) => v.toLowerCase()))
  const matches = options.filter((o) => !picked.has(o.toLowerCase()) && o.toLowerCase().includes(q))
  const showList = open && !disabled && matches.length > 0
  const current = Math.min(active, matches.length - 1)

  const pick = (entry: string) => {
    onChange([...value, entry])
    setQuery('')
    setActive(0)
  }

  const onKeyDown = (e: KeyboardEvent<HTMLInputElement>) => {
    if (e.key === 'ArrowDown') {
      e.preventDefault()
      setOpen(true)
      setActive(matches.length ? (current + 1) % matches.length : 0)
    } else if (e.key === 'ArrowUp') {
      e.preventDefault()
      setActive(matches.length ? (current - 1 + matches.length) % matches.length : 0)
    } else if (e.key === 'Enter') {
      // Never submit the form from here.
      e.preventDefault()
      const m = matches[current]
      if (showList && m) pick(m)
    } else if (e.key === 'Escape') {
      setOpen(false)
    } else if (e.key === 'Backspace' && query === '' && value.length > 0) {
      onChange(value.slice(0, -1))
    }
  }

  return (
    <div className="relative">
      <div
        className={fieldClass(
          invalid,
          cn('flex min-h-10 flex-wrap items-center gap-1.5 py-1.5', disabled && 'opacity-50'),
        )}
      >
        {value.map((v) => (
          <span
            key={v}
            className="bg-primary/15 text-fg inline-flex items-center gap-1 rounded-full px-2.5 py-0.5 text-xs font-medium"
          >
            {v}
            {!disabled && (
              <button
                type="button"
                aria-label={`Remove ${v}`}
                className="text-muted hover:text-fg"
                onClick={() => onChange(value.filter((x) => x !== v))}
              >
                <X className="size-3" aria-hidden />
              </button>
            )}
          </span>
        ))}
        {!disabled && (
          <input
            id={id}
            role="combobox"
            aria-expanded={showList}
            aria-controls={listId}
            aria-autocomplete="list"
            aria-activedescendant={showList ? `${listId}-${current}` : undefined}
            aria-invalid={invalid || undefined}
            aria-describedby={describedBy}
            className="min-w-24 flex-1 bg-transparent text-sm outline-none"
            placeholder={value.length === 0 ? placeholder : undefined}
            value={query}
            onChange={(e) => {
              setQuery(e.target.value)
              setActive(0)
              setOpen(true)
            }}
            onFocus={() => setOpen(true)}
            onBlur={() => setOpen(false)}
            onKeyDown={onKeyDown}
          />
        )}
      </div>
      {showList && (
        <ul
          id={listId}
          role="listbox"
          className="border-line bg-bg absolute z-10 mt-1 max-h-60 w-full overflow-auto rounded-md border py-1 shadow-lg"
        >
          {matches.map((m, i) => (
            <li
              key={m}
              id={`${listId}-${i}`}
              role="option"
              aria-selected={i === current}
              className={cn('cursor-pointer px-3 py-1.5 text-sm', i === current && 'bg-primary/15')}
              // mousedown, not click: the input's blur would close the list first.
              onMouseDown={(e) => {
                e.preventDefault()
                pick(m)
              }}
            >
              {m}
            </li>
          ))}
        </ul>
      )}
    </div>
  )
}
