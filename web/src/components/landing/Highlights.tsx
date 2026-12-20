import {
  usePublicClogHiscores,
  usePublicDeathHiscores,
  usePublicLootHiscores,
} from '@/api/hooks/public'
import { ClogHiscores } from './ClogHiscores'
import { DeathHiscores } from './DeathHiscores'
import { LootHiscores } from './LootHiscores'
import { SectionHeading } from './SectionHeading'

/**
 * This month's clog, loot and death boards under one heading, so the month is said once. A board with no
 * entries (or that failed to load) is left out; with none left the whole section is.
 */
export function Highlights() {
  const clogs = usePublicClogHiscores().data
  const loot = usePublicLootHiscores().data
  const deaths = usePublicDeathHiscores().data

  const hasClogs = !!clogs && clogs.entries.length > 0
  const hasLoot = !!loot && loot.entries.length > 0
  const hasDeaths = !!deaths && deaths.entries.length > 0

  if (!hasClogs && !hasLoot && !hasDeaths) return null

  const monthStart = (hasClogs ? clogs : hasLoot ? loot : deaths)!.monthStartUtc
  const month = new Date(monthStart).toLocaleString('en-US', {
    month: 'long',
    year: 'numeric',
    timeZone: 'UTC',
  })

  return (
    <section id="highlights" className="mx-auto max-w-5xl scroll-mt-20 px-4 py-16 sm:px-6 sm:py-20">
      <SectionHeading
        eyebrow="Monthly hiscores"
        title={`Highlights from ${month}`}
        description="Resets on the 1st (UTC)."
      />
      {hasClogs && <ClogHiscores entries={clogs.entries} />}
      {hasLoot && <LootHiscores entries={loot.entries} />}
      {hasDeaths && <DeathHiscores entries={deaths.entries} />}
    </section>
  )
}
