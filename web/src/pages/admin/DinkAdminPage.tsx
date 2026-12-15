import { useState } from 'react'
import { useAuth } from '@/auth'
import { hasOwnerAccess } from '@/auth/roles'
import { DinkConfigTab } from '@/components/admin/dink/DinkConfigTab'
import { DinkLogTab } from '@/components/admin/dink/DinkLogTab'
import { DinkTokenTab } from '@/components/admin/dink/DinkTokenTab'
import { DinkWebhooksTab } from '@/components/admin/dink/DinkWebhooksTab'
import { ConfirmDialog, PageHeader, TabPanel, Tabs } from '@/components/ui'

const TABS = [
  { id: 'config', label: 'Config' },
  { id: 'token', label: 'Token' },
  { id: 'webhooks', label: 'Webhooks' },
  { id: 'log', label: 'Request log' },
]

function DinkAdmin() {
  const [tab, setTab] = useState('config')
  const [pending, setPending] = useState<string | null>(null)
  // Edited config text, kept here so switching tabs doesn't lose it. null = nothing edited.
  const [configText, setConfigText] = useState<string | null>(null)

  const change = (id: string) => {
    if (tab === 'config' && configText !== null) setPending(id)
    else setTab(id)
  }

  return (
    <>
      <Tabs tabs={TABS} value={tab} onChange={change} label="Dink admin sections" />
      <TabPanel id="config" value={tab}>
        <DinkConfigTab text={configText} onText={setConfigText} />
      </TabPanel>
      <TabPanel id="token" value={tab}>
        <DinkTokenTab />
      </TabPanel>
      <TabPanel id="webhooks" value={tab}>
        <DinkWebhooksTab />
      </TabPanel>
      <TabPanel id="log" value={tab}>
        <DinkLogTab />
      </TabPanel>
      <ConfirmDialog
        open={pending !== null}
        title="Leave with unsaved changes?"
        description="The Dink config has edits that are not saved. Leaving this tab keeps them until you reload the page."
        confirmLabel="Leave tab"
        onConfirm={() => {
          setTab(pending!)
          setPending(null)
        }}
        onCancel={() => setPending(null)}
      />
    </>
  )
}

export function Component() {
  const { user } = useAuth()
  return (
    <>
      <PageHeader
        title="Dink admin"
        description="Config, ingest token, Discord webhooks and the request log for the Dink relay. Owner only."
      />
      {hasOwnerAccess(user?.appRole) ? (
        <DinkAdmin />
      ) : (
        <p className="text-muted text-sm">Only the Owner can manage Dink.</p>
      )}
    </>
  )
}
