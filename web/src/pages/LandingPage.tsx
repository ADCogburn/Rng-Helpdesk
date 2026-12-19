import {
  AboutSection,
  BigDrops,
  DeathHiscores,
  CurrentEvent,
  Hero,
  JoinSection,
  LandingFooter,
  LootHiscores,
  RankLadder,
} from '@/components/landing'
import { SiteNav } from '@/components/layout/SiteNav'

export function Component() {
  return (
    <div className="bg-bg min-h-screen">
      <SiteNav sections />
      <main>
        <Hero />
        <AboutSection />
        <RankLadder />
        <BigDrops />
        <LootHiscores />
        <DeathHiscores />
        <CurrentEvent />
        <JoinSection />
      </main>
      <LandingFooter />
    </div>
  )
}
