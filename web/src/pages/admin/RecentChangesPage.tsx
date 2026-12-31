import { useState } from 'react'
import { Link } from 'react-router'
import { useRecentPointChanges, type RecentPointChange } from '@/api/hooks/admin'
import { Card, ErrorState, PageHeader, Skeleton } from '@/components/ui'

const FILTERS = [
  { key: 'All', label: 'All' },
  { key: 'Activity', label: 'Monthly activity' },
  { key: 'Event', label: 'Events / competitions' },
  { key: 'Other', label: 'Staff and requests' },
] as const

function Row({ change }: { change: RecentPointChange }) {
  const rankMoved =
    change.rankBefore && change.rankAfter && change.rankBefore.name !== change.rankAfter.name
  return (
    <tr className="border-border border-t">
      <td className="text-muted py-2 pr-4 whitespace-nowrap">
        {new Date(change.occurredAt).toLocaleString()}
      </td>
      <td className="py-2 pr-4">
        <Link to={`/admin/members/${change.userId}`} className="hover:underline">
          {change.name}
        </Link>
      </td>
      <td className="py-2 pr-4 font-medium whitespace-nowrap">
        {change.delta > 0 ? `+${change.delta}` : change.delta}
      </td>
      <td className="py-2 pr-4">{change.reason}</td>
      <td className="text-muted py-2 whitespace-nowrap">
        {rankMoved ? `${change.rankBefore!.name} → ${change.rankAfter!.name}` : ''}
      </td>
    </tr>
  )
}

export function Component() {
  const changes = useRecentPointChanges()
  const [filter, setFilter] = useState<(typeof FILTERS)[number]['key']>('All')

  if (changes.isPending) return <Skeleton className="h-64" />
  if (changes.isError)
    return (
      <ErrorState
        error={changes.error}
        title="Couldn't load recent changes"
        onRetry={() => changes.refetch()}
      />
    )

  const shown = changes.data.filter((c) => filter === 'All' || c.source === filter)
  return (
    <>
      <PageHeader
        title="Recent changes"
        description="The newest clan point changes across all members, including the monthly activity awards and event results."
      />
      <div className="mb-4 flex flex-wrap gap-2">
        {FILTERS.map((f) => (
          <button
            key={f.key}
            type="button"
            aria-pressed={filter === f.key}
            onClick={() => setFilter(f.key)}
            className={`rounded-md border px-3 py-1 text-sm ${
              filter === f.key ? 'bg-surface-2 font-medium' : 'text-muted'
            }`}
          >
            {f.label}
          </button>
        ))}
      </div>
      <Card>
        {shown.length === 0 ? (
          <p className="text-muted text-sm">No point changes to show.</p>
        ) : (
          <div className="overflow-x-auto">
            <table className="w-full text-left text-sm">
              <thead className="text-muted">
                <tr>
                  <th className="pr-4 pb-2 font-medium">When</th>
                  <th className="pr-4 pb-2 font-medium">Member</th>
                  <th className="pr-4 pb-2 font-medium">Points</th>
                  <th className="pr-4 pb-2 font-medium">Reason</th>
                  <th className="pb-2 font-medium">Rank change</th>
                </tr>
              </thead>
              <tbody>
                {shown.map((c, i) => (
                  <Row key={`${c.userId}-${c.occurredAt}-${i}`} change={c} />
                ))}
              </tbody>
            </table>
          </div>
        )}
      </Card>
    </>
  )
}
