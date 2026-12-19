import { usePublicLootHiscores } from '@/api/hooks/public'
import { RankBadge } from '@/components/ui'
import { formatCompact, formatNumber } from '@/lib/format'
import { ItemIcon } from './BigDrops'
import { SectionHeading } from './SectionHeading'

/** This month's best single drop per member. Left out while loading, on error, or when nothing qualifies. */
export function LootHiscores() {
  const query = usePublicLootHiscores()

  if (!query.data || query.data.entries.length === 0) return null

  const { entries, monthStartUtc } = query.data
  const month = new Date(monthStartUtc).toLocaleString('en-US', {
    month: 'long',
    year: 'numeric',
    timeZone: 'UTC',
  })

  return (
    <section id="loot-hiscores" className="mx-auto max-w-5xl scroll-mt-20 px-4 py-16 sm:px-6 sm:py-20">
      <SectionHeading
        eyebrow="Loot hiscores"
        title={`Best drops of ${month}`}
        description="Each member's biggest single drop this month. Resets on the 1st (UTC)."
      />
      <ol aria-label="Monthly loot hiscores" className="grid gap-4 md:grid-cols-3">
        {entries.map((d, i) => (
          <li key={`${d.runescapeUsername}-${d.itemId}`} className="border-line bg-surface min-w-0 rounded-xl border p-5">
            <p className="text-primary mb-2 text-sm font-bold">#{i + 1}</p>
            <ItemIcon drop={d} />
            <p className="text-center text-base font-bold">
              {d.itemName}
              {d.quantity > 1 && <span className="text-muted font-normal"> × {formatNumber(d.quantity)}</span>}
            </p>
            <p className="text-primary mt-3 text-center text-2xl font-bold tabular-nums">
              {formatCompact(d.priceEach * d.quantity)} gp
            </p>
            <div className="border-line mt-4 flex items-center justify-between gap-2 border-t pt-3 text-sm">
              <span className="min-w-0 truncate font-medium">{d.runescapeUsername}</span>
              {d.rank && <RankBadge rank={d.rank} size="sm" />}
            </div>
          </li>
        ))}
      </ol>
    </section>
  )
}
