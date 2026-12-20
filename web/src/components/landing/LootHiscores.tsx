import type { BigDrop } from '@/api/types'
import { RankBadge } from '@/components/ui'
import { formatCompact, formatNumber } from '@/lib/format'
import { ItemIcon } from './BigDrops'
import { HighlightBoard } from './HighlightBoard'

/** Each member's biggest single drop this month. */
export function LootHiscores({ entries }: { entries: BigDrop[] }) {
  return (
    <HighlightBoard
      id="loot-hiscores"
      title="Biggest loot"
      description="Each member's biggest single drop."
    >
      <ol aria-label="Monthly loot hiscores" className="grid gap-4 md:grid-cols-3">
        {entries.map((d, i) => (
          <li
            key={`${d.runescapeUsername}-${d.itemId}`}
            className="border-line bg-surface min-w-0 rounded-xl border p-5"
          >
            <p className="text-primary mb-2 text-sm font-bold">#{i + 1}</p>
            <ItemIcon drop={d} />
            <p className="text-center text-base font-bold">
              {d.itemName}
              {d.quantity > 1 && (
                <span className="text-muted font-normal"> × {formatNumber(d.quantity)}</span>
              )}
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
    </HighlightBoard>
  )
}
