import { useAuth } from '@/auth'
import { SiteNav } from '@/components/layout/SiteNav'
import { RouteFallback } from '@/components/layout/RouteFallback'
import { Badge, Card, PageHeader, RankBadge } from '@/components/ui'
import { formatDate, formatNumber } from '@/lib/format'
import { roleLabel } from '@/lib/ranks'

/** The same facts the Discord `/whoami` command shows: RSNs, rank, points and role. */
export function Component() {
  const { user } = useAuth()
  if (!user) return <RouteFallback />

  const rows: [string, React.ReactNode][] = [
    ['Discord', user.discordAccount.username],
    ['Rank', <RankBadge key="rank" rank={user.rank} />],
    ['Clan points', formatNumber(user.clanPoints)],
    ['Role', <Badge key="role">{roleLabel(user.appRole)}</Badge>],
    [
      'RuneScape accounts',
      user.runescapeAccounts.length ? (
        <ul key="rsns">
          {user.runescapeAccounts.map((a) => (
            <li key={a.username}>{a.username}</li>
          ))}
        </ul>
      ) : (
        'None linked'
      ),
    ],
    ['Member since', formatDate(user.dateCreated)],
  ]

  return (
    <div className="bg-bg min-h-screen">
      <SiteNav />
      <main className="mx-auto flex max-w-3xl flex-col gap-6 px-4 py-10 sm:px-6 sm:py-14">
        <PageHeader title="Account Information" description="What the clan has on file for you." />
        <Card padding="lg">
          <dl className="grid gap-4 sm:grid-cols-[10rem_1fr]">
            {rows.map(([label, value]) => (
              <div key={label} className="contents">
                <dt className="text-muted text-sm">{label}</dt>
                <dd>{value}</dd>
              </div>
            ))}
          </dl>
        </Card>
      </main>
    </div>
  )
}
