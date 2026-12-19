import { Skull } from 'lucide-react'
import { useState } from 'react'
import { API_BASE } from '@/api/client'
import { usePublicDeathHiscores } from '@/api/hooks/public'
import type { PublicTopKiller } from '@/api/types'
import { RankBadge } from '@/components/ui'
import { formatNumber } from '@/lib/format'
import { SectionHeading } from './SectionHeading'

/** The stored image (an API path) or the wiki's; a skull when it does not load. */
function KillerImage({ killer }: { killer: PublicTopKiller }) {
  const [failed, setFailed] = useState(false)
  const src = killer.imageUrl.startsWith('/') ? `${API_BASE}${killer.imageUrl}` : killer.imageUrl

  return (
    <div className="bg-raised grid size-14 shrink-0 place-items-center rounded-xl">
      {failed ? (
        <Skull aria-hidden className="text-muted size-7" />
      ) : (
        <img
          src={src}
          alt=""
          loading="lazy"
          className="max-h-12 max-w-12 object-contain"
          onError={() => setFailed(true)}
        />
      )}
    </div>
  )
}

/** This month's top five members by deaths. Left out while loading, on error, or when nobody has died. */
export function DeathHiscores() {
  const query = usePublicDeathHiscores()

  if (!query.data || query.data.entries.length === 0) return null

  const { entries, monthStartUtc } = query.data
  const month = new Date(monthStartUtc).toLocaleString('en-US', {
    month: 'long',
    year: 'numeric',
    timeZone: 'UTC',
  })

  return (
    <section
      id="death-hiscores"
      className="mx-auto max-w-5xl scroll-mt-20 px-4 py-16 sm:px-6 sm:py-20"
    >
      <SectionHeading
        eyebrow="Death hiscores"
        title={`Most deaths of ${month}`}
        description="Who has died the most this month, and what keeps killing them. Resets on the 1st (UTC)."
      />
      <ol aria-label="Monthly death hiscores" className="grid gap-4 sm:grid-cols-2 lg:grid-cols-3">
        {entries.map((e, i) => (
          <li
            key={e.runescapeUsername}
            className="border-line bg-surface min-w-0 rounded-xl border p-5"
          >
            <p className="text-primary mb-2 text-sm font-bold">#{i + 1}</p>
            <p className="text-primary text-3xl font-bold tabular-nums">
              {formatNumber(e.deaths)}{' '}
              <span className="text-muted text-base font-normal">
                {e.deaths === 1 ? 'death' : 'deaths'}
              </span>
            </p>
            {e.topKiller && (
              <div className="mt-3 flex items-center gap-3">
                <KillerImage killer={e.topKiller} />
                <p className="min-w-0 text-sm">
                  <span className="text-muted block">Highest killer</span>
                  <span className="block truncate font-bold">{e.topKiller.name}</span>
                  <span className="text-muted block">{formatNumber(e.topKiller.deaths)}×</span>
                </p>
              </div>
            )}
            <div className="border-line mt-4 flex items-center justify-between gap-2 border-t pt-3 text-sm">
              <span className="min-w-0 truncate font-medium">{e.runescapeUsername}</span>
              {e.rank && <RankBadge rank={e.rank} size="sm" />}
            </div>
          </li>
        ))}
      </ol>
    </section>
  )
}
