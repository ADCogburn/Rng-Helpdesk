import { useState } from 'react'
import { useNavigate } from 'react-router'
import { errorMessage } from '@/api/errors'
import { useCreateGuidePage } from '@/api/hooks/guides'
import type { GuidePageKind, GuideSectionView } from '@/api/types'
import { Button, Dialog, FormField, Input, Select, Textarea } from '@/components/ui'

/** The "+" dialog: a guide (in a section) or a concept (no section, not listed). */
export function NewPageDialog({
  open,
  onClose,
  sections,
  initialName = '',
  onCreated,
}: {
  open: boolean
  onClose: () => void
  sections: GuideSectionView[]
  /** Prefills the name, e.g. from a red `[[ ]]` link. */
  initialName?: string
  /** Stay where you are (e.g. in the editor) instead of opening the new page. */
  onCreated?: (page: { id: number; name: string }) => void
}) {
  const navigate = useNavigate()
  const create = useCreateGuidePage()
  const [kind, setKind] = useState<GuidePageKind>('Guide')
  const [name, setName] = useState(initialName)
  const [sectionId, setSectionId] = useState<number | ''>(sections[0]?.id ?? '')
  const [body, setBody] = useState('')
  const [error, setError] = useState<string | null>(null)

  const submit = () =>
    create.mutate(
      {
        name,
        kind,
        sectionId: kind === 'Guide' && sectionId !== '' ? sectionId : null,
        body,
      },
      {
        // From a red link the new page opens straight in its editor.
        onSuccess: (page) =>
          onCreated
            ? onCreated(page)
            : navigate(`/guides/${page.id}`, { state: initialName ? { edit: true } : undefined }),
        onError: (e) => setError(errorMessage(e)),
      },
    )

  return (
    <Dialog
      open={open}
      onClose={onClose}
      title="New page"
      footer={
        <>
          <Button variant="secondary" onClick={onClose}>
            Cancel
          </Button>
          <Button
            loading={create.isPending}
            disabled={name.trim() === '' || body.trim() === ''}
            onClick={submit}
          >
            Create
          </Button>
        </>
      }
    >
      <div className="flex flex-col gap-4">
        <FormField label="Type">
          {({ id }) => (
            <Select id={id} value={kind} onChange={(e) => setKind(e.target.value as GuidePageKind)}>
              <option value="Guide">Guide (listed in a section)</option>
              <option value="Concept">Concept (not listed or searched)</option>
            </Select>
          )}
        </FormField>
        <FormField label="Name" required error={error}>
          {(c) => (
            <Input {...c} value={name} maxLength={100} onChange={(e) => setName(e.target.value)} />
          )}
        </FormField>
        {kind === 'Guide' && (
          <FormField label="Section">
            {({ id }) => (
              <Select
                id={id}
                value={sectionId}
                onChange={(e) => setSectionId(e.target.value === '' ? '' : Number(e.target.value))}
              >
                {sections.map((s) => (
                  <option key={s.id} value={s.id}>
                    {s.name}
                  </option>
                ))}
              </Select>
            )}
          </FormField>
        )}
        <FormField label="Text (markdown)" required>
          {(c) => (
            <Textarea {...c} rows={8} value={body} onChange={(e) => setBody(e.target.value)} />
          )}
        </FormField>
      </div>
    </Dialog>
  )
}
