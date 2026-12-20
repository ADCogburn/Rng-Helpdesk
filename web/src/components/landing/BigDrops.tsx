import { Backpack } from 'lucide-react'
import { useState } from 'react'
import { API_BASE } from '@/api/client'
import { usePublicBigDrops } from '@/api/hooks/public'
import type { BigDrop } from '@/api/types'
import { EmptyState, RankBadge, Skeleton } from '@/components/ui'
import { formatCompact, formatNumber, formatTimeAgo } from '@/lib/format'
import { SectionHeading } from './SectionHeading'

const FADE = 'linear-gradient(90deg, #000 0, #000 72%, transparent 100%)'
const fadeStyle = { maskImage: FADE, WebkitMaskImage: FADE }

/** The wiki's file for an item: first letter capitalised, spaces as underscores. */
function wikiIconUrl(itemName: string) {
  const name = itemName.trim().replace(/ /g, '_')
  return `https://oldschool.runescape.wiki/images/${encodeURIComponent(name.charAt(0).toUpperCase() + name.slice(1))}.png`
}

/** Stored icon first, the wiki and then the RuneLite icon cache as backups, a loot bag when neither loads. */
export function ItemIcon({ drop }: { drop: Pick<BigDrop, 'itemId' | 'itemName' | 'hasIcon'> }) {
  const sources = [
    ...(drop.hasIcon ? [`${API_BASE}/public/items/${drop.itemId}/icon`] : []),
    wikiIconUrl(drop.itemName),
    `https://static.runelite.net/cache/item/icon/${drop.itemId}.png`,
  ]
  const [failed, setFailed] = useState(0)
  const src = sources[failed]

  return (
    <div className="bg-raised mx-auto mb-3 grid size-[4.5rem] place-items-center rounded-2xl shadow-[0_0_18px_color-mix(in_srgb,var(--color-primary)_25%,transparent)]">
      {src ? (
        <img
          src={src}
          alt=""
          loading="lazy"
          className="max-h-12 max-w-12 object-contain [image-rendering:pixelated]"
          onError={() => setFailed((n) => n + 1)}
        />
      ) : (
        <Backpack aria-hidden className="text-muted size-9" />
      )}
    </div>
  )
}

function DropCard({ drop, latest }: { drop: BigDrop; latest: boolean }) {
  return (
    <li
      data-latest={latest || undefined}
      className="border-line bg-surface relative min-w-0 shrink-0 basis-[78%] snap-start overflow-hidden rounded-xl border p-5 transition hover:-translate-y-1 md:basis-auto"
      style={
        latest
          ? { borderColor: 'color-mix(in srgb, var(--color-primary) 55%, var(--color-line))' }
          : undefined
      }
    >
      {latest && (
        <div
          aria-hidden
          className="pointer-events-none absolute inset-0"
          style={{
            background:
              'radial-gradient(circle at 50% 0%, color-mix(in srgb, var(--color-primary) 20%, transparent), transparent 70%)',
          }}
        />
      )}
      <div className="relative">
        <ItemIcon drop={drop} />
        <p className="text-center text-base font-bold">
          {drop.itemName}
          {drop.quantity > 1 && (
            <span className="text-muted font-normal"> × {formatNumber(drop.quantity)}</span>
          )}
        </p>
        {drop.source && <p className="text-muted mt-0.5 text-center text-xs">{drop.source}</p>}
        <p className="text-primary mt-3 text-center text-2xl font-bold tabular-nums">
          {formatCompact(drop.priceEach * drop.quantity)} gp
        </p>
        <p className="text-muted text-center text-[0.7rem] tabular-nums">
          {drop.quantity > 1
            ? `${formatNumber(drop.quantity)} × ${formatNumber(drop.priceEach)} gp each`
            : `${formatNumber(drop.priceEach)} gp`}
        </p>
        <div className="border-line mt-4 flex items-center justify-between gap-2 border-t pt-3 text-sm">
          <span className="min-w-0 truncate font-medium">{drop.runescapeUsername}</span>
          {drop.rank && <RankBadge rank={drop.rank} size="sm" />}
        </div>
        <p className="text-muted mt-1.5 text-xs">{formatTimeAgo(drop.recordedUtc)}</p>
      </div>
    </li>
  )
}

/** A blurred stand-in for the next drop. Decorative: it suggests more without rendering a real one. */
function GhostCard() {
  return (
    <li
      aria-hidden
      className="border-line bg-surface hidden min-w-0 overflow-hidden rounded-xl border p-5 opacity-60 select-none md:block"
    >
      <div className="bg-raised mx-auto mb-3 grid size-[4.5rem] place-items-center rounded-2xl blur-[5px]">
        <Backpack className="text-muted size-9" />
      </div>
      <p className="text-center text-base font-bold blur-[6px]">Dragon claws</p>
      <p className="text-muted mt-0.5 text-center text-xs blur-[5px]">Chambers of Xeric</p>
      <p className="text-primary mt-3 text-center text-2xl font-bold blur-[7px]">98M gp</p>
    </li>
  )
}

export function BigDrops() {
  const query = usePublicBigDrops()

  // A section that cannot load is left out entirely rather than shown as an error box.
  if (query.isError) return null

  let body
  if (query.isPending) {
    body = (
      <div aria-busy="true" className="grid gap-4 md:grid-cols-3">
        {[0, 1, 2].map((i) => (
          <Skeleton key={i} className="h-72" />
        ))}
      </div>
    )
  } else if (query.data.drops.length === 0) {
    body = (
      <EmptyState
        icon={<Backpack aria-hidden />}
        title="No big drops yet"
        description="Item stacks worth 1M gp or more in total show up here as soon as a member gets one."
      />
    )
  } else {
    const drops = query.data.drops
    body = (
      <ol
        aria-label="Latest big drops"
        className="flex snap-x gap-4 overflow-x-auto pb-2 md:grid md:grid-cols-[repeat(3,minmax(0,1fr))_8rem] md:overflow-visible md:pb-0"
        style={fadeStyle}
      >
        {drops.map((d, i) => (
          <DropCard key={`${d.recordedUtc}-${d.itemId}-${i}`} drop={d} latest={i === 0} />
        ))}
        {drops.length >= 3 && <GhostCard />}
      </ol>
    )
  }

  return (
    <section id="big-drops" className="mx-auto max-w-5xl scroll-mt-20 px-4 py-16 sm:px-6 sm:py-20">
      <SectionHeading
        eyebrow="Clan loot"
        title="Latest big drops"
        description="The newest hauls worth 1M gp or more."
      />
      {body}
    </section>
  )
}
