import { useEffect, useState } from 'react'
import { API_BASE } from '@/api/client'
import { errorMessage } from '@/api/errors'
import { useGuideItemSearch } from '@/api/hooks/guides'
import type { GuideItemMatch } from '@/api/types'
import { Button, Dialog, Input, Spinner } from '@/components/ui'

/** Search OSRS items by name and pick one; the caller inserts its picture into the text. */
export function ItemPicDialog({
  open,
  onClose,
  onPick,
  title = 'Embed an item picture',
  description = 'Search the OSRS item name, then pick one.',
  initialTerm = '',
}: {
  open: boolean
  onClose: () => void
  onPick: (item: GuideItemMatch) => void
  title?: string
  description?: string
  initialTerm?: string
}) {
  const [term, setTerm] = useState(initialTerm)
  const [debounced, setDebounced] = useState(initialTerm.trim())

  useEffect(() => {
    const t = setTimeout(() => setDebounced(term.trim()), 300)
    return () => clearTimeout(t)
  }, [term])

  const search = useGuideItemSearch(open ? debounced : '')
  // Looking: waiting out the typing pause, or the server is checking the cache and the wiki.
  const looking = term.trim().length >= 2 && (term.trim() !== debounced || search.isFetching)
  const items = search.data?.items ?? []

  return (
    <Dialog
      open={open}
      onClose={onClose}
      title={title}
      description={description}
      footer={
        <Button variant="secondary" onClick={onClose}>
          Cancel
        </Button>
      }
    >
      <div className="flex flex-col gap-3">
        <Input
          aria-label="Item name"
          placeholder="e.g. Dragon scimitar"
          value={term}
          onChange={(e) => setTerm(e.target.value)}
          autoFocus
        />
        {search.isError && (
          <p role="alert" className="text-danger text-sm">
            {errorMessage(search.error)}
          </p>
        )}
        {looking && (
          <p className="text-muted flex items-center gap-2 text-sm">
            <Spinner size="sm" label="Searching" /> Searching…
          </p>
        )}
        {!looking && search.isSuccess && debounced.length >= 2 && items.length === 0 && (
          <p className="text-muted text-sm">No items found.</p>
        )}
        <ul className="flex max-h-72 flex-col overflow-y-auto">
          {items.map((item) => (
            <li key={item.id}>
              <button
                type="button"
                onClick={() => onPick(item)}
                className="hover:bg-raised flex w-full items-center gap-3 rounded-md px-2 py-1.5 text-left"
              >
                <img
                  src={`${API_BASE}/public/items/${item.id}/icon`}
                  alt=""
                  className="h-8 w-8 object-contain"
                />
                {item.name}
              </button>
            </li>
          ))}
        </ul>
      </div>
    </Dialog>
  )
}
