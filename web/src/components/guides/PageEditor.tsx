import { useQueryClient } from '@tanstack/react-query'
import { useEffect, useLayoutEffect, useRef, useState } from 'react'
import { useBlocker } from 'react-router'
import { api } from '@/api/client'
import { ApiError, errorMessage } from '@/api/errors'
import {
  useDeleteGuideItemLink,
  useGuideItemSearch,
  useGuideNames,
  useGuides,
  useSaveGuideItemLink,
  useSaveGuidePage,
} from '@/api/hooks/guides'
import { queryKeys } from '@/api/queryKeys'
import type { GuidePageResponse } from '@/api/types'
import { NewPageDialog } from '@/components/guides/NewPageDialog'
import { ItemPicDialog } from '@/components/guides/ItemPicDialog'
import { WikiMarkdown } from '@/components/guides/WikiMarkdown'
import { API_BASE } from '@/api/client'
import type { GuideItemMatch } from '@/api/types'
import { itemPicMarkdown, itemSuggestionMarkdown, openItemQuery } from '@/lib/itemPic'
import { openWikiLink, suggestPages } from '@/lib/wikiLinks'
import {
  Button,
  Dialog,
  Input,
  Select,
  Spinner,
  TabPanel,
  Tabs,
  Textarea,
  useToast,
} from '@/components/ui'

/**
 * Raw markdown with Write / Preview tabs. A save carries the version it started from; when the
 * page moved on the server answers 409, the newer text shows above, and the member's own text stays
 * in the box so they can resave on top of it deliberately.
 */
export function PageEditor({ page, onDone }: { page: GuidePageResponse; onDone: () => void }) {
  const toast = useToast()
  const qc = useQueryClient()
  const save = useSaveGuidePage(page.id)
  const guides = useGuides().data
  const sections = guides?.sections ?? []
  const isStaff = guides?.canAdmin ?? false
  const [tab, setTab] = useState('write')
  const [body, setBody] = useState(page.body)
  const [summary, setSummary] = useState('')
  const [sectionId, setSectionId] = useState<number | null>(page.sectionId)
  const [baseVersion, setBaseVersion] = useState(page.version)
  const [picking, setPicking] = useState(false)
  const textRef = useRef<HTMLTextAreaElement>(null)
  const names = useGuideNames().data?.pages ?? []
  // Where the cursor goes after an edit that changed the text (auto-closed brackets, a picked link).
  const nextCursor = useRef<number | null>(null)
  const [cursor, setCursor] = useState(0)
  const [dismissed, setDismissed] = useState(false)
  const [chosen, setChosen] = useState(0)
  const [itemChosen, setItemChosen] = useState(0)
  const [itemQuery, setItemQuery] = useState('')
  // The `:name` being taught an icon: where it sits in the text and what was typed.
  const [teach, setTeach] = useState<{ start: number; end: number; name: string } | null>(null)
  const saveLink = useSaveGuideItemLink()
  const deleteLink = useDeleteGuideItemLink()
  const [newer, setNewer] = useState<GuidePageResponse | null>(null)

  // Put the picture at the cursor (or the end when the box never had focus).
  const insertPic = (item: { id: number; name: string }) => {
    const md = itemPicMarkdown(item)
    const at = textRef.current?.selectionStart ?? body.length
    const end = textRef.current?.selectionEnd ?? at
    setBody(body.slice(0, at) + md + body.slice(end))
    setPicking(false)
  }

  useLayoutEffect(() => {
    if (nextCursor.current === null) return
    textRef.current?.setSelectionRange(nextCursor.current, nextCursor.current)
    nextCursor.current = null
  })

  // Typing `[[` closes it with `]]`; what is typed inside suggests guides and concepts.
  const onText = (e: React.ChangeEvent<HTMLTextAreaElement>) => {
    let value = e.target.value
    const at = e.target.selectionStart
    if (
      value.length > body.length &&
      value.slice(at - 2, at) === '[[' &&
      value.slice(at, at + 2) !== ']]'
    ) {
      value = value.slice(0, at) + ']]' + value.slice(at)
      nextCursor.current = at
    }
    setBody(value)
    setCursor(at)
    setDismissed(false)
    setChosen(0)
    setItemChosen(0)
  }

  const open = dismissed ? null : openWikiLink(body, cursor)
  const suggestions = open ? suggestPages(open.query, names) : []

  // `:name` item suggestions: an overlay only, so typing on is never blocked.
  const itemOpen = dismissed || open ? null : openItemQuery(body, cursor)
  const typed = itemOpen?.query.trim() ?? ''
  useEffect(() => {
    const t = setTimeout(() => setItemQuery(typed), 250)
    return () => clearTimeout(t)
  }, [typed])
  const itemSearch = useGuideItemSearch(itemOpen ? itemQuery : '')
  const itemLooking = itemOpen !== null && (typed !== itemQuery || itemSearch.isFetching)
  const itemHits = itemOpen && typed === itemQuery ? (itemSearch.data?.items ?? []) : []
  const exact = itemHits.some((i) => i.name.toLowerCase() === typed.toLowerCase())
  // The last entry lets the writer pick an icon for a name nothing matches yet.
  const canTeach = itemOpen !== null && !itemLooking && itemSearch.isSuccess && !exact
  const itemRows: Array<GuideItemMatch | 'teach'> = [
    ...itemHits,
    ...(canTeach ? (['teach'] as const) : []),
  ]

  const pickTeachIcon = (item: GuideItemMatch) => {
    if (!teach) return
    const named = { id: item.id, name: teach.name }
    saveLink.mutate(
      { name: teach.name, itemId: item.id },
      { onError: (e) => toast.error(errorMessage(e)) },
    )
    const md = itemSuggestionMarkdown(named)
    setBody(body.slice(0, teach.start) + md + body.slice(teach.end))
    nextCursor.current = teach.start + md.length
    setCursor(teach.start + md.length)
    setTeach(null)
  }

  const [creating, setCreating] = useState<{ name: string; start: number } | null>(null)
  const pageTyped = open?.query.trim() ?? ''
  const canCreatePage =
    pageTyped !== '' && !names.some((p) => p.name.toLowerCase() === pageTyped.toLowerCase())

  const pick = (name: string) => {
    if (!open) return
    const closing = body.slice(cursor, cursor + 2) === ']]' ? cursor + 2 : cursor
    const link = `[[${name}]]`
    setBody(body.slice(0, open.start) + link + body.slice(closing))
    nextCursor.current = open.start + link.length
    setCursor(open.start + link.length)
  }

  const pickItem = (item: GuideItemMatch) => {
    if (!itemOpen) return
    const md = itemSuggestionMarkdown(item)
    setBody(body.slice(0, itemOpen.start) + md + body.slice(cursor))
    nextCursor.current = itemOpen.start + md.length
    setCursor(itemOpen.start + md.length)
  }

  const onKey = (e: React.KeyboardEvent<HTMLTextAreaElement>) => {
    if (suggestions.length === 0) {
      // Only arrows, Tab and Esc are taken, and only while the list shows; Enter and typing stay yours.
      if (!itemOpen || itemRows.length === 0) return
      if (e.key === 'ArrowDown' || e.key === 'ArrowUp') {
        e.preventDefault()
        setItemChosen(
          (c) => (c + (e.key === 'ArrowDown' ? 1 : itemRows.length - 1)) % itemRows.length,
        )
      } else if (e.key === 'Tab') {
        e.preventDefault()
        const row = itemRows[Math.min(itemChosen, itemRows.length - 1)]!
        if (row === 'teach')
          setTeach({ start: itemOpen.start, end: cursor, name: itemOpen.query.trim() })
        else pickItem(row)
      } else if (e.key === 'Escape') {
        setDismissed(true)
      }
      return
    }
    if (e.key === 'ArrowDown' || e.key === 'ArrowUp') {
      e.preventDefault()
      setChosen(
        (c) => (c + (e.key === 'ArrowDown' ? 1 : suggestions.length - 1)) % suggestions.length,
      )
    } else if (e.key === 'Enter' || e.key === 'Tab') {
      e.preventDefault()
      pick(suggestions[Math.min(chosen, suggestions.length - 1)]!.name)
    } else if (e.key === 'Escape') {
      setDismissed(true)
    }
  }

  const [saved, setSaved] = useState(false)
  const dirty =
    !saved && (body !== page.body || sectionId !== page.sectionId || summary.trim() !== '')
  // Leaving the page (links, back button) with unsaved changes asks first.
  const blocker = useBlocker(dirty)
  useEffect(() => {
    if (!dirty) return
    const warn = (e: BeforeUnloadEvent) => e.preventDefault()
    window.addEventListener('beforeunload', warn)
    return () => window.removeEventListener('beforeunload', warn)
  }, [dirty])

  const submit = (afterSave?: () => void) =>
    save.mutate(
      { baseVersion, body, sectionId, summary: summary.trim() || undefined },
      {
        onSuccess: () => {
          toast.success('Saved.')
          setSaved(true)
          if (afterSave) setTimeout(afterSave, 0)
          else onDone()
        },
        onError: async (e) => {
          if (!(e instanceof ApiError && e.status === 409)) return void toast.error(errorMessage(e))
          // Show what the server has now; resaving builds on that version, on purpose.
          const current = await api.get<GuidePageResponse>(`/guides/${page.id}`)
          qc.setQueryData(queryKeys.guides.page(page.id), current)
          setNewer(current)
          setBaseVersion(current.version)
        },
      },
    )

  return (
    <div className="flex flex-col gap-4">
      {newer && (
        <div role="alert" className="border-warning rounded-md border p-3 text-sm">
          <p className="font-medium">
            Someone saved this page while you were editing. Your text is still in the box; save
            again to put it on top of theirs.
          </p>
          <details className="mt-2">
            <summary className="cursor-pointer">Their version ({newer.author})</summary>
            <pre className="bg-raised mt-2 overflow-x-auto rounded-md p-3 whitespace-pre-wrap">
              {newer.body}
            </pre>
          </details>
        </div>
      )}
      <Tabs
        label="Editor"
        value={tab}
        onChange={setTab}
        tabs={[
          { id: 'write', label: 'Write' },
          { id: 'preview', label: 'Preview' },
        ]}
      />
      <TabPanel id="write" value={tab} className="flex flex-col gap-2">
        <Button
          variant="secondary"
          size="sm"
          className="self-start"
          onClick={() => setPicking(true)}
        >
          Embed pic
        </Button>
        <Textarea
          ref={textRef}
          aria-label="Page text (markdown)"
          rows={18}
          value={body}
          onChange={onText}
          onKeyDown={onKey}
          onKeyUp={(e) => setCursor(e.currentTarget.selectionStart)}
          onClick={(e) => setCursor(e.currentTarget.selectionStart)}
        />
        {open && canCreatePage && (
          <button
            type="button"
            className="border-line bg-surface hover:bg-raised max-w-sm self-start rounded-md border px-3 py-1.5 text-left text-sm"
            onMouseDown={(e) => {
              e.preventDefault()
              setCreating({ name: pageTyped, start: open.start })
            }}
          >
            Create “{pageTyped}” as a guide or concept…
          </button>
        )}
        {suggestions.length > 0 && (
          <ul
            role="listbox"
            aria-label="Link suggestions"
            className="border-line bg-surface max-w-sm rounded-md border p-1 text-sm shadow-md"
          >
            {suggestions.map((p, i) => (
              <li key={p.id} role="option" aria-selected={i === chosen}>
                <button
                  type="button"
                  className={`flex w-full items-center justify-between gap-3 rounded px-2 py-1 text-left ${i === chosen ? 'bg-raised' : ''}`}
                  onMouseDown={(e) => {
                    e.preventDefault()
                    pick(p.name)
                  }}
                >
                  <span>{p.name}</span>
                  <span className="text-muted text-xs">{p.kind}</span>
                </button>
              </li>
            ))}
          </ul>
        )}
        {itemOpen && (itemLooking || itemRows.length > 0) && (
          <ul
            role="listbox"
            aria-label="Item suggestions"
            className="border-line bg-surface max-w-sm rounded-md border p-1 text-sm shadow-md"
          >
            {itemLooking && (
              <li className="text-muted flex items-center gap-2 px-2 py-1">
                <Spinner size="sm" label="Searching" /> Searching…
              </li>
            )}
            {!itemLooking &&
              itemRows.map((row, i) => (
                <li
                  key={row === 'teach' ? 'teach' : `${row.id}-${row.name}`}
                  role="option"
                  aria-selected={i === itemChosen}
                >
                  <div
                    className={`flex items-center rounded ${i === itemChosen ? 'bg-raised' : ''}`}
                  >
                    <button
                      type="button"
                      className="flex min-w-0 flex-1 items-center gap-2 px-2 py-1 text-left"
                      onMouseDown={(e) => {
                        e.preventDefault()
                        if (row === 'teach')
                          setTeach({ start: itemOpen.start, end: cursor, name: typed })
                        // The ref is only written when the click runs, not during render.
                        // eslint-disable-next-line react-hooks/refs
                        else pickItem(row)
                      }}
                    >
                      {row === 'teach' ? (
                        <span className="text-muted">Pick an icon for “{typed}”…</span>
                      ) : (
                        <>
                          <img
                            src={`${API_BASE}/public/items/${row.id}/icon`}
                            alt=""
                            className="h-6 w-6 object-contain"
                          />
                          <span className="truncate">{row.name}</span>
                        </>
                      )}
                    </button>
                    {row !== 'teach' && row.linked && isStaff && (
                      <button
                        type="button"
                        className="text-muted hover:text-danger px-2 text-xs"
                        aria-label={`Remove the link for ${row.name}`}
                        onMouseDown={(e) => {
                          e.preventDefault()
                          deleteLink.mutate(row.name, {
                            onError: (err) => toast.error(errorMessage(err)),
                          })
                        }}
                      >
                        Remove
                      </button>
                    )}
                  </div>
                </li>
              ))}
          </ul>
        )}
      </TabPanel>
      {creating && (
        <NewPageDialog
          open
          onClose={() => setCreating(null)}
          sections={guides?.sections ?? []}
          initialName={creating.name}
          onCreated={(created) => {
            // Complete the link being typed with the new page's name; the text stays as it was.
            const closing = body.slice(cursor, cursor + 2) === ']]' ? cursor + 2 : cursor
            const link = `[[${created.name}]]`
            setBody(body.slice(0, creating.start) + link + body.slice(closing))
            nextCursor.current = creating.start + link.length
            setCreating(null)
          }}
        />
      )}
      {teach && (
        <ItemPicDialog
          open
          onClose={() => setTeach(null)}
          onPick={pickTeachIcon}
          title={`Pick an icon for “${teach.name}”`}
          description="Everyone will see this name suggested with the icon you pick."
          initialTerm={teach.name}
        />
      )}
      <ItemPicDialog open={picking} onClose={() => setPicking(false)} onPick={insertPic} />
      <TabPanel id="preview" value={tab}>
        <div className="border-line min-h-40 rounded-md border p-4">
          <WikiMarkdown>{body}</WikiMarkdown>
        </div>
      </TabPanel>
      {page.kind === 'Guide' && (
        <label className="flex flex-col gap-1.5 text-sm font-medium">
          Section
          <Select value={sectionId ?? ''} onChange={(e) => setSectionId(Number(e.target.value))}>
            {sections.map((s) => (
              <option key={s.id} value={s.id}>
                {s.name}
              </option>
            ))}
          </Select>
        </label>
      )}
      <Input
        aria-label="What changed (optional)"
        placeholder="What changed? (optional)"
        maxLength={200}
        value={summary}
        onChange={(e) => setSummary(e.target.value)}
      />
      <div className="flex gap-2">
        <Button loading={save.isPending} disabled={body.trim() === ''} onClick={() => submit()}>
          Save
        </Button>
        <Button variant="secondary" onClick={onDone}>
          Cancel
        </Button>
      </div>
      <Dialog
        open={blocker.state === 'blocked'}
        onClose={() => blocker.reset?.()}
        title="Unsaved changes"
        description="You have changes to this page that are not saved."
        size="sm"
        dismissible={!save.isPending}
        footer={
          <>
            <Button variant="ghost" disabled={save.isPending} onClick={() => blocker.reset?.()}>
              Keep editing
            </Button>
            <Button variant="danger" disabled={save.isPending} onClick={() => blocker.proceed?.()}>
              Discard
            </Button>
            <Button
              loading={save.isPending}
              disabled={body.trim() === ''}
              onClick={() => submit(() => blocker.proceed?.())}
            >
              Save
            </Button>
          </>
        }
      >
        {null}
      </Dialog>
    </div>
  )
}
