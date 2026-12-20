import { useQueryClient } from '@tanstack/react-query'
import { useLayoutEffect, useRef, useState } from 'react'
import { api } from '@/api/client'
import { ApiError, errorMessage } from '@/api/errors'
import { useGuideNames, useGuides, useSaveGuidePage } from '@/api/hooks/guides'
import { queryKeys } from '@/api/queryKeys'
import type { GuidePageResponse } from '@/api/types'
import { ItemPicDialog } from '@/components/guides/ItemPicDialog'
import { WikiMarkdown } from '@/components/guides/WikiMarkdown'
import { itemPicMarkdown } from '@/lib/itemPic'
import { openWikiLink, suggestPages } from '@/lib/wikiLinks'
import { Button, Input, Select, TabPanel, Tabs, Textarea, useToast } from '@/components/ui'

/**
 * Raw markdown with Write / Preview tabs. A save carries the version it started from; when the
 * page moved on the server answers 409, the newer text shows above, and the member's own text stays
 * in the box so they can resave on top of it deliberately.
 */
export function PageEditor({ page, onDone }: { page: GuidePageResponse; onDone: () => void }) {
  const toast = useToast()
  const qc = useQueryClient()
  const save = useSaveGuidePage(page.id)
  const sections = useGuides().data?.sections ?? []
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
  }

  const open = dismissed ? null : openWikiLink(body, cursor)
  const suggestions = open ? suggestPages(open.query, names) : []

  const pick = (name: string) => {
    if (!open) return
    const closing = body.slice(cursor, cursor + 2) === ']]' ? cursor + 2 : cursor
    const link = `[[${name}]]`
    setBody(body.slice(0, open.start) + link + body.slice(closing))
    nextCursor.current = open.start + link.length
    setCursor(open.start + link.length)
  }

  const onKey = (e: React.KeyboardEvent<HTMLTextAreaElement>) => {
    if (suggestions.length === 0) return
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

  const submit = () =>
    save.mutate(
      { baseVersion, body, sectionId, summary: summary.trim() || undefined },
      {
        onSuccess: () => {
          toast.success('Saved.')
          onDone()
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
      </TabPanel>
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
        <Button loading={save.isPending} disabled={body.trim() === ''} onClick={submit}>
          Save
        </Button>
        <Button variant="secondary" onClick={onDone}>
          Cancel
        </Button>
      </div>
    </div>
  )
}
