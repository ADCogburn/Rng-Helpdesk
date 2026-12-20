import { ArrowDown, ArrowUp, Trash2 } from 'lucide-react'
import { useState } from 'react'
import { errorMessage } from '@/api/errors'
import {
  useCreateGuideSection,
  useDeleteGuideSection,
  useRenameGuideSection,
  useReorderGuideSections,
} from '@/api/hooks/guides'
import type { GuideSectionView } from '@/api/types'
import { Button, Input, useToast } from '@/components/ui'

function SectionRow({
  section,
  index,
  all,
}: {
  section: GuideSectionView
  index: number
  all: GuideSectionView[]
}) {
  const toast = useToast()
  const rename = useRenameGuideSection()
  const reorder = useReorderGuideSections()
  const remove = useDeleteGuideSection()
  const [name, setName] = useState(section.name)
  const fail = (e: unknown) => toast.error(errorMessage(e))

  const move = (by: number) => {
    const ids = all.map((s) => s.id)
    const [id] = ids.splice(index, 1)
    ids.splice(index + by, 0, id!)
    reorder.mutate(ids, { onError: fail })
  }

  return (
    <li className="flex flex-wrap items-center gap-2">
      <Input
        aria-label={`Name of ${section.name}`}
        value={name}
        onChange={(e) => setName(e.target.value)}
        className="max-w-56"
      />
      <Button
        size="sm"
        variant="secondary"
        disabled={name.trim() === '' || name.trim() === section.name}
        loading={rename.isPending}
        onClick={() => rename.mutate({ id: section.id, name }, { onError: fail })}
      >
        Rename
      </Button>
      <Button
        size="sm"
        variant="ghost"
        aria-label={`Move ${section.name} up`}
        disabled={index === 0}
        onClick={() => move(-1)}
      >
        <ArrowUp aria-hidden className="size-4" />
      </Button>
      <Button
        size="sm"
        variant="ghost"
        aria-label={`Move ${section.name} down`}
        disabled={index === all.length - 1}
        onClick={() => move(1)}
      >
        <ArrowDown aria-hidden className="size-4" />
      </Button>
      <Button
        size="sm"
        variant="ghost"
        aria-label={`Delete ${section.name}`}
        onClick={() =>
          remove.mutate(section.id, {
            onSuccess: () => toast.success('Section deleted.'),
            onError: fail,
          })
        }
      >
        <Trash2 aria-hidden className="size-4" />
      </Button>
    </li>
  )
}

/** Staff: add, rename, reorder and delete (empty only) sections. */
export function SectionManager({ sections }: { sections: GuideSectionView[] }) {
  const toast = useToast()
  const create = useCreateGuideSection()
  const [name, setName] = useState('')

  return (
    <div className="flex flex-col gap-3">
      <ul className="flex flex-col gap-2">
        {sections.map((s, i) => (
          <SectionRow key={s.id} section={s} index={i} all={sections} />
        ))}
      </ul>
      <form
        className="flex flex-wrap items-center gap-2"
        onSubmit={(e) => {
          e.preventDefault()
          create.mutate(name, {
            onSuccess: () => setName(''),
            onError: (err) => toast.error(errorMessage(err)),
          })
        }}
      >
        <Input
          aria-label="New section name"
          placeholder="New section"
          value={name}
          onChange={(e) => setName(e.target.value)}
          className="max-w-56"
        />
        <Button type="submit" size="sm" disabled={name.trim() === ''} loading={create.isPending}>
          Add section
        </Button>
      </form>
    </div>
  )
}
