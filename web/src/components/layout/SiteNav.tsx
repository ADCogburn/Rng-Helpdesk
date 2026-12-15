import { Link } from 'react-router'
import { Swords } from 'lucide-react'
import { ThemeToggle } from '@/components/ui'
import { cn } from '@/lib/cn'
import { clan } from '@/config/clan'
import { AccountNavActions } from './AccountNavActions'

const sectionLinks = [
  { href: '#ranks', label: 'Ranks' },
  { href: '#leaderboard', label: 'Leaderboard' },
  { href: '#join', label: 'Join' },
]

export interface SiteNavProps {
  /** Shows the landing page's in-page section links; only the landing page has those sections. */
  sections?: boolean
}

/** Top bar of the public site and the member profile. */
export function SiteNav({ sections = false }: SiteNavProps) {
  const brand = (
    <>
      <Swords aria-hidden className="text-primary size-6" />
      <span className="font-display text-xl font-bold tracking-wide">{clan.name}</span>
    </>
  )
  const brandClass = 'flex items-center gap-2'
  const brandLabel = `${clan.name} home`

  return (
    <header className="border-line/60 bg-bg/80 sticky top-0 z-40 border-b backdrop-blur-md">
      <nav
        aria-label="Primary"
        className="mx-auto grid h-16 max-w-6xl grid-cols-[1fr_auto_1fr] items-center gap-4 px-4 sm:px-6"
      >
        {sections ? (
          <a href="#top" className={cn(brandClass, 'justify-self-start')} aria-label={brandLabel}>
            {brand}
          </a>
        ) : (
          <Link to="/" className={cn(brandClass, 'justify-self-start')} aria-label={brandLabel}>
            {brand}
          </Link>
        )}
        {sections ? (
          <ul className="hidden items-center gap-1 md:flex">
            {sectionLinks.map((l) => (
              <li key={l.href}>
                <a
                  href={l.href}
                  className="text-muted hover:text-fg hover:bg-raised rounded-md px-3 py-2 text-sm font-medium transition"
                >
                  {l.label}
                </a>
              </li>
            ))}
          </ul>
        ) : (
          <div aria-hidden />
        )}
        <div className="flex items-center gap-2 justify-self-end">
          <ThemeToggle />
          <AccountNavActions />
        </div>
      </nav>
    </header>
  )
}
