import { useState } from 'react'
import { useGuideNames, useGuides } from '@/api/hooks/guides'
import { Markdown } from '@/components/guides/Markdown'
import { NewPageDialog } from '@/components/guides/NewPageDialog'

/**
 * Markdown whose `[[ ]]` links resolve against the live pages: blue when the page exists, red when
 * it doesn't (or is archived). Members who may create pages get a dialog from a red link.
 */
export function WikiMarkdown({ children }: { children: string }) {
  const names = useGuideNames()
  const guides = useGuides()
  const [creating, setCreating] = useState<string | null>(null)

  return (
    <>
      <Markdown
        wiki={{
          pages: names.data?.pages ?? [],
          onCreate: guides.data?.canEdit ? setCreating : undefined,
        }}
      >
        {children}
      </Markdown>
      {creating !== null && guides.data && (
        <NewPageDialog
          open
          onClose={() => setCreating(null)}
          sections={guides.data.sections}
          initialName={creating}
        />
      )}
    </>
  )
}
