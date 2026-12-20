import {
  AboutSection,
  BigDrops,
  CurrentEvent,
  Hero,
  JoinSection,
  LandingFooter,
  Highlights,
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
        <Highlights />
        <CurrentEvent />
        <JoinSection />
      </main>
      <LandingFooter />
    </div>
  )
}
