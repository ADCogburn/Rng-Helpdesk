import { Link } from 'react-router'
import { rankDifferences, useRankSync, type RankSyncItem } from '@/api/hooks/admin'
import { Card, CardHeader, EmptyState, ErrorState, PageHeader, Skeleton } from '@/components/ui'

const label = (role: string | null) => (role ? role.replace(/_/g, ' ') : '-')

const STATUS_TEXT: Record<RankSyncItem['status'], string> = {
  NeedsRankUp: 'Rank up in game',
  ClanRankHigher: 'Clan rank is higher',
  Mismatch: 'Ranks differ',
  NotInGroup: 'Not in the group',
}

function Rows({ items }: { items: RankSyncItem[] }) {
  return (
    <ul className="divide-line divide-y">
      {items.map((i) => (
        <li key={i.userId}>
          <Link
            to={`/admin/members/${i.userId}`}
            className="hover:bg-raised/50 -mx-2 flex flex-wrap items-center gap-x-4 gap-y-1 rounded-md px-2 py-2.5"
          >
            <span className="min-w-0 flex-1 truncate font-medium">{i.rsn}</span>
            <span className="text-muted w-40 text-sm">Site: {i.siteRank}</span>
            <span className="text-muted w-44 text-sm capitalize">Clan: {label(i.womRole)}</span>
            <span className="w-40 text-right text-sm">{STATUS_TEXT[i.status]}</span>
          </Link>
        </li>
      ))}
    </ul>
  )
}

export function Component() {
  const sync = useRankSync()
  const data = sync.data
  const differences = data ? rankDifferences(data.items) : []
  const missing = data ? data.items.filter((i) => i.status === 'NotInGroup') : []

  return (
    <>
      <PageHeader
        title="Rank sync"
        description="Members whose site rank doesn't match their role in the clan's Wise Old Man group."
      />
      {sync.isError ? (
        <ErrorState error={sync.error} title="Couldn't load rank differences" onRetry={() => sync.refetch()} />
      ) : sync.isPending || !data ? (
        <Skeleton className="h-40" />
      ) : !data.configured ? (
        <EmptyState
          title="No Wise Old Man group is set up"
          description="Set the group id and verification code to compare ranks."
        />
      ) : data.error ? (
        <ErrorState error={new Error(data.error)} title="Wise Old Man couldn't be read" onRetry={() => sync.refetch()} />
      ) : (
        <div className="space-y-6">
          <Card>
            <CardHeader title="Rank differences" description="Change these in game, or fix the site rank." />
            {differences.length === 0 ? (
              <EmptyState title="Every member's rank matches" />
            ) : (
              <Rows items={differences} />
            )}
          </Card>
          {missing.length > 0 && (
            <Card>
              <CardHeader title="Not in the group" description="None of these members' RSNs is in the Wise Old Man group." />
              <Rows items={missing} />
            </Card>
          )}
        </div>
      )}
    </>
  )
}
