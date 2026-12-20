import type { PublicClogHiscore } from '@/api/types'
import { RankBadge } from '@/components/ui'
import { ItemIcon } from './BigDrops'
import { HighlightBoard } from './HighlightBoard'

/** "0.4%" for a rare item, "12%" once it is common enough that decimals add nothing. */
function formatPercent(p: number) {
  return `${p < 10 ? Number(p.toFixed(2)) : Math.round(p)}%`
}

/** This month's rarest collection log item per member. */
export function ClogHiscores({ entries }: { entries: PublicClogHiscore[] }) {
  return (
    <HighlightBoard
      id="clog-hiscores"
      title="Rarest clogs"
      description="Each member's rarest collection log item, by how few players have it."
    >
      <ol aria-label="Monthly clog hiscores" className="grid gap-4 md:grid-cols-3">
        {entries.map((c, i) => (
          <li
            key={`${c.runescapeUsername}-${c.itemId}`}
            className="border-line bg-surface min-w-0 rounded-xl border p-5"
          >
            <p className="text-primary mb-2 text-sm font-bold">#{i + 1}</p>
            <ItemIcon drop={c} />
            <p className="text-center text-base font-bold">{c.itemName}</p>
            {c.source && <p className="text-muted mt-0.5 text-center text-xs">{c.source}</p>}
            <p className="text-primary mt-3 text-center text-2xl font-bold tabular-nums">
              {formatPercent(c.completionPercent)}
            </p>
            <p className="text-muted text-center text-[0.7rem]">of players have it</p>
            <div className="border-line mt-4 flex items-center justify-between gap-2 border-t pt-3 text-sm">
              <span className="min-w-0 truncate font-medium">{c.runescapeUsername}</span>
              {c.rank && <RankBadge rank={c.rank} size="sm" />}
            </div>
          </li>
        ))}
      </ol>
    </HighlightBoard>
  )
}
