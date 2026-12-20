import { render, screen, within } from '@testing-library/react'
import { MemoryRouter } from 'react-router'
import { beforeEach, describe, expect, it, vi } from 'vitest'
import { Component as LandingPage } from '@/pages/LandingPage'
import * as hooks from '@/api/hooks/public'
import { AuthContext, type AuthContextValue } from '@/auth/AuthContext'

vi.mock('@/api/hooks/public')

const q = (over: Record<string, unknown>) =>
  ({
    isPending: false,
    isError: false,
    error: null,
    refetch: vi.fn(),
    data: undefined,
    ...over,
  }) as never

const ranksData = {
  ranks: Array.from({ length: 12 }, (_, i) => ({
    rank: { id: i + 1, name: `Rank ${i + 1}` },
    pointsRequired: i * 100,
  })),
}
const overviewData = {
  activeMemberCount: 42,
  totalClanPoints: 12345,
  rankDistribution: [{ rank: { id: 1, name: 'Rank 1' }, count: 7 }],
}
const bigDrop = (i: number, over: Record<string, unknown> = {}) => ({
  runescapeUsername: `Looter ${i}`,
  rank: { id: 6, name: 'Rune' },
  itemId: i,
  itemName: `Item ${i}`,
  quantity: 1,
  priceEach: 1_600_000_000,
  source: 'Zulrah',
  recordedUtc: new Date(Date.now() - i * 3_600_000).toISOString(),
  hasIcon: true,
  ...over,
})
const bigDrops = [bigDrop(1), bigDrop(2, { quantity: 3, hasIcon: false }), bigDrop(3)]

function renderPage() {
  return render(
    <MemoryRouter>
      <AuthContext.Provider value={{ status: 'anonymous', user: null } as AuthContextValue}>
        <LandingPage />
      </AuthContext.Provider>
    </MemoryRouter>,
  )
}

beforeEach(() => {
  vi.mocked(hooks.usePublicOverview).mockReturnValue(q({ data: overviewData }))
  vi.mocked(hooks.usePublicRanks).mockReturnValue(q({ data: ranksData }))
  vi.mocked(hooks.usePublicBigDrops).mockReturnValue(q({ data: { drops: bigDrops } }))
  vi.mocked(hooks.usePublicCurrentEvent).mockReturnValue(q({ data: { event: null } }))
  vi.mocked(hooks.usePublicClogHiscores).mockReturnValue(q({}))
  vi.mocked(hooks.usePublicLootHiscores).mockReturnValue(q({}))
  vi.mocked(hooks.usePublicDeathHiscores).mockReturnValue(q({}))
})

describe('LandingPage', () => {
  it('renders stats, ladder with member counts and join steps', () => {
    renderPage()
    expect(screen.getByRole('heading', { level: 1 })).toBeInTheDocument()
    expect(screen.getByText('12,345')).toBeInTheDocument()
    const ladder = document.getElementById('ranks')!
    expect(within(ladder).getAllByRole('listitem')).toHaveLength(12)
    expect(within(ladder).getByText('7 members')).toBeInTheDocument()
    expect(screen.getByRole('heading', { name: 'How to join' })).toBeInTheDocument()
  })

  it('explains the /apply application process', () => {
    renderPage()
    const join = document.getElementById('join')!
    const steps = within(join).getAllByRole('listitem')
    expect(steps).toHaveLength(5)
    expect(within(join).getByRole('heading', { name: 'Run /apply' })).toBeInTheDocument()
    expect(within(join).getByText(/favorite boss/)).toBeInTheDocument()
    expect(within(join).getByText(/private channel/)).toBeInTheDocument()
    expect(within(join).getByText(/DM with the result/)).toBeInTheDocument()
    expect(within(join).getByRole('link', { name: 'Join our Discord' })).toBeInTheDocument()
  })

  it('shows skeletons while loading', () => {
    vi.mocked(hooks.usePublicRanks).mockReturnValue(q({ isPending: true }))
    vi.mocked(hooks.usePublicBigDrops).mockReturnValue(q({ isPending: true }))
    const { container } = renderPage()
    expect(container.querySelectorAll('[aria-busy="true"]')).toHaveLength(2)
  })

  it('shows retryable errors per section', () => {
    vi.mocked(hooks.usePublicRanks).mockReturnValue(q({ isError: true, error: new Error('x') }))
    vi.mocked(hooks.usePublicBigDrops).mockReturnValue(q({ isError: true, error: new Error('x') }))
    renderPage()
    expect(screen.getByText(/couldn't load the rank ladder/i)).toBeInTheDocument()
    expect(screen.getAllByRole('button', { name: /try again/i })).toHaveLength(1)
    expect(document.getElementById('big-drops')).toBeNull()
    expect(screen.queryByText(/latest big drops/i)).toBeNull()
  })

  it('shows empty states', () => {
    vi.mocked(hooks.usePublicRanks).mockReturnValue(q({ data: { ranks: [] } }))
    renderPage()
    expect(screen.getByText('No ranks yet')).toBeInTheDocument()
  })

  it('renders the three latest big drops with a decorative ghost card', () => {
    renderPage()
    const list = screen.getByRole('list', { name: 'Latest big drops' })
    expect(within(list).getAllByRole('listitem')).toHaveLength(3)
    expect(within(list).getByText('Item 1')).toBeInTheDocument()
    expect(within(list).getByText(/× 3/)).toBeInTheDocument()
    expect(within(list).getAllByText('1.6B gp')).toHaveLength(2)
    expect(within(list).getByText('4.8B gp')).toBeInTheDocument()
    expect(within(list).getByText(/3 × 1,600,000,000 gp each/)).toBeInTheDocument()
    expect(within(list).getByText('Looter 1')).toBeInTheDocument()
    expect(list.querySelectorAll('li[aria-hidden="true"]')).toHaveLength(1)
    expect(list.querySelector('img')?.getAttribute('src')).toBe('/api/public/items/1/icon')
    expect(list.querySelectorAll('img')[1]?.getAttribute('src')).toContain(
      'oldschool.runescape.wiki',
    )
  })

  it('shows no ghost card with fewer than three drops, and an empty state with none', () => {
    vi.mocked(hooks.usePublicBigDrops).mockReturnValue(q({ data: { drops: bigDrops.slice(0, 2) } }))
    const { unmount } = renderPage()
    const list = screen.getByRole('list', { name: 'Latest big drops' })
    expect(list.querySelectorAll('li[aria-hidden="true"]')).toHaveLength(0)
    unmount()
    vi.mocked(hooks.usePublicBigDrops).mockReturnValue(q({ data: { drops: [] } }))
    renderPage()
    expect(screen.getByText('No big drops yet')).toBeInTheDocument()
  })

  it('leaves out the current event card when nothing is live', () => {
    renderPage()
    expect(document.getElementById('current-event')).toBeNull()
  })

  it('shows the current event with its top three, linking to the members-only page', () => {
    vi.mocked(hooks.usePublicCurrentEvent).mockReturnValue(
      q({
        data: {
          event: {
            id: 7,
            name: 'Cooking week',
            category: 'Skilling',
            metrics: ['cooking'],
            targetAmount: null,
            startUtc: '2026-12-20T00:00:00Z',
            endUtc: '2026-12-27T00:00:00Z',
            standings: [
              { place: 1, rsn: 'Alpha', gain: 2_500_000 },
              { place: 2, rsn: 'Bravo', gain: 1_000_000 },
            ],
          },
        },
      }),
    )
    renderPage()
    const card = document.getElementById('current-event')!
    expect(within(card).getByRole('link')).toHaveAttribute('href', '/events/7')
    expect(within(card).getByText('Cooking week')).toBeInTheDocument()
    const rows = within(within(card).getByRole('list', { name: 'Top three' })).getAllByRole(
      'listitem',
    )
    expect(rows).toHaveLength(2)
    expect(rows[0]).toHaveTextContent('Alpha')
    expect(rows[0]).toHaveTextContent('2.5M xp')
  })

  describe('highlights', () => {
    const month = '2026-12-01T00:00:00Z'
    const clog = {
      runescapeUsername: 'Lucky',
      rank: null,
      itemId: 5,
      itemName: 'Tumeken’s shadow',
      completionPercent: 0.4,
      source: 'Tombs of Amascut',
      recordedUtc: '2026-12-03T00:00:00Z',
      hasIcon: false,
    }

    it('leaves the section out when every board is empty', () => {
      vi.mocked(hooks.usePublicClogHiscores).mockReturnValue(
        q({ data: { monthStartUtc: month, entries: [] } }),
      )
      renderPage()
      expect(document.getElementById('highlights')).toBeNull()
    })

    it('says the month once and stacks only the boards that have entries', () => {
      vi.mocked(hooks.usePublicClogHiscores).mockReturnValue(
        q({ data: { monthStartUtc: month, entries: [clog] } }),
      )
      vi.mocked(hooks.usePublicLootHiscores).mockReturnValue(
        q({ data: { monthStartUtc: month, entries: [bigDrop(1)] } }),
      )
      renderPage()
      const section = document.getElementById('highlights')!
      expect(
        within(section).getByRole('heading', { name: 'Highlights from December 2026' }),
      ).toBeInTheDocument()
      expect(within(section).getAllByText(/December/)).toHaveLength(1)
      expect(within(section).getByRole('heading', { name: 'Rarest clogs' })).toBeInTheDocument()
      expect(within(section).getByRole('heading', { name: 'Biggest loot' })).toBeInTheDocument()
      expect(within(section).queryByRole('heading', { name: 'Most deaths' })).toBeNull()
      const card = within(section).getByRole('list', { name: 'Monthly clog hiscores' })
      expect(card).toHaveTextContent('0.4%')
      expect(card).toHaveTextContent('Tombs of Amascut')
    })
  })
})
