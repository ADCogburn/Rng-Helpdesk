import { useQueryClient } from '@tanstack/react-query'
import { useState } from 'react'
import { api } from '@/api/client'
import { ApiError, errorMessage } from '@/api/errors'
import { useGuides, useSaveGuidePage } from '@/api/hooks/guides'
import { queryKeys } from '@/api/queryKeys'
import type { GuidePageResponse } from '@/api/types'
import { Markdown } from '@/components/guides/Markdown'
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
  const [newer, setNewer] = useState<GuidePageResponse | null>(null)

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
      <TabPanel id="write" value={tab}>
        <Textarea
          aria-label="Page text (markdown)"
          rows={18}
          value={body}
          onChange={(e) => setBody(e.target.value)}
        />
      </TabPanel>
      <TabPanel id="preview" value={tab}>
        <div className="border-line min-h-40 rounded-md border p-4">
          <Markdown>{body}</Markdown>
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
