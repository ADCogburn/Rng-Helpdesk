import { useState } from 'react'
import {
  useDinkLog,
  useDinkRouting,
  type DinkLogFilters,
  type DinkLogItem,
} from '@/api/hooks/admin'
import {
  Badge,
  Button,
  Dialog,
  EmptyState,
  ErrorState,
  FormField,
  Input,
  Select,
  Skeleton,
  Table,
  TableBody,
  TableHead,
  Td,
  Th,
  Tr,
} from '@/components/ui'
import { formatDateTime } from './format'

const OUTCOMES = [
  'Relayed',
  'Dropped',
  'InvalidToken',
  'InvalidPayload',
  'UnknownPlayer',
  'InactiveMember',
  'HashMismatch',
  'RateLimited',
  'RelayFailed',
]
const PAGE_SIZE = 50

const tone = (item: DinkLogItem) =>
  item.outcome === 'Relayed' ? 'success' : item.accepted ? 'warning' : 'danger'

function prettyPayload(json: string | null) {
  if (!json) return '(no payload)'
  try {
    return JSON.stringify(JSON.parse(json), null, 2)
  } catch {
    return json
  }
}

export function DinkLogTab() {
  const types = useDinkRouting()
  const [draft, setDraft] = useState({ outcome: '', type: '', rsn: '', from: '', to: '' })
  const [applied, setApplied] = useState(draft)
  const [page, setPage] = useState(1)
  const [open, setOpen] = useState<DinkLogItem | null>(null)

  const filters: DinkLogFilters = {
    outcome: applied.outcome || undefined,
    type: applied.type || undefined,
    rsn: applied.rsn.trim() || undefined,
    // Date inputs are local days: from is the start of that day, to the end of it.
    from: applied.from ? new Date(`${applied.from}T00:00:00`).toISOString() : undefined,
    to: applied.to ? new Date(`${applied.to}T23:59:59.999`).toISOString() : undefined,
    page,
    pageSize: PAGE_SIZE,
  }
  const log = useDinkLog(filters)
  const set = (key: keyof typeof draft) => (e: { target: { value: string } }) =>
    setDraft((d) => ({ ...d, [key]: e.target.value }))
  const totalPages = log.data ? Math.max(1, Math.ceil(log.data.total / PAGE_SIZE)) : 1

  return (
    <div className="space-y-4">
      <form
        className="flex flex-wrap items-end gap-3"
        onSubmit={(e) => {
          e.preventDefault()
          setApplied(draft)
          setPage(1)
        }}
      >
        <FormField label="Outcome">
          {(c) => (
            <Select id={c.id} value={draft.outcome} onChange={set('outcome')}>
              <option value="">All</option>
              {OUTCOMES.map((o) => (
                <option key={o}>{o}</option>
              ))}
            </Select>
          )}
        </FormField>
        <FormField label="Type">
          {(c) => (
            <Select id={c.id} value={draft.type} onChange={set('type')}>
              <option value="">All</option>
              {types.data?.types.map((t) => (
                <option key={t.type} value={t.type}>
                  {t.label}
                </option>
              ))}
            </Select>
          )}
        </FormField>
        <FormField label="RSN">
          {(c) => <Input id={c.id} value={draft.rsn} onChange={set('rsn')} />}
        </FormField>
        <FormField label="From">
          {(c) => <Input id={c.id} type="date" value={draft.from} onChange={set('from')} />}
        </FormField>
        <FormField label="To">
          {(c) => <Input id={c.id} type="date" value={draft.to} onChange={set('to')} />}
        </FormField>
        <Button type="submit">Apply filters</Button>
      </form>

      {log.isPending ? (
        <Skeleton className="h-64" />
      ) : log.isError ? (
        <ErrorState error={log.error} title="Couldn't load the log" onRetry={() => log.refetch()} />
      ) : log.data.items.length === 0 ? (
        <EmptyState title="No requests match" />
      ) : (
        <>
          <Table>
            <TableHead>
              <tr>
                <Th>Time</Th>
                <Th>Type</Th>
                <Th>RSN</Th>
                <Th>Outcome</Th>
              </tr>
            </TableHead>
            <TableBody>
              {log.data.items.map((item) => (
                <Tr key={item.id} className="cursor-pointer" onClick={() => setOpen(item)}>
                  <Td>
                    <button
                      type="button"
                      className="text-left hover:underline"
                      onClick={(e) => {
                        e.stopPropagation()
                        setOpen(item)
                      }}
                    >
                      {formatDateTime(item.receivedUtc)}
                    </button>
                  </Td>
                  <Td>{item.type ?? '—'}</Td>
                  <Td>{item.rsn ?? '—'}</Td>
                  <Td>
                    <Badge tone={tone(item)}>{item.outcome}</Badge>
                  </Td>
                </Tr>
              ))}
            </TableBody>
          </Table>
          <div className="flex items-center justify-between text-sm">
            <span className="text-muted">
              {log.data.total} requests · page {page} of {totalPages}
            </span>
            <div className="flex gap-2">
              <Button
                variant="secondary"
                size="sm"
                disabled={page <= 1}
                onClick={() => setPage(page - 1)}
              >
                Previous
              </Button>
              <Button
                variant="secondary"
                size="sm"
                disabled={page >= totalPages}
                onClick={() => setPage(page + 1)}
              >
                Next
              </Button>
            </div>
          </div>
        </>
      )}

      <Dialog
        open={open !== null}
        onClose={() => setOpen(null)}
        title={open ? `${open.outcome}${open.rsn ? ` · ${open.rsn}` : ''}` : ''}
        description={open ? `${formatDateTime(open.receivedUtc)} · ${open.reason}` : undefined}
      >
        {open && (
          <>
            {open.discordOutcome && (
              <p className="text-muted mb-2 text-sm">Discord: {open.discordOutcome}</p>
            )}
            <pre
              aria-label="Payload JSON"
              className="bg-raised max-h-96 overflow-auto rounded-md p-3 text-xs"
            >
              {prettyPayload(open.payloadJson)}
            </pre>
          </>
        )}
      </Dialog>
    </div>
  )
}
