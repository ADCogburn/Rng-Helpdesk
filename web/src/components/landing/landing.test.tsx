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
const entries = [1, 2, 3, 4, 5].map((position) => ({
  position,
  runescapeUsername: `Player ${position}`,
  rank: { id: 6, name: 'Rune' },
  clanPoints: 1000 - position,
}))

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
  vi.mocked(hooks.usePublicLeaderboard).mockReturnValue(q({ data: { entries } }))
  vi.mocked(hooks.usePublicBigDrops).mockReturnValue(q({ data: { drops: bigDrops } }))
})

describe('LandingPage', () => {
  it('renders stats, ladder with member counts, podium and join steps', () => {
    renderPage()
    expect(screen.getByRole('heading', { level: 1 })).toBeInTheDocument()
    expect(screen.getByText('12,345')).toBeInTheDocument()
    const ladder = document.getElementById('ranks')!
    expect(within(ladder).getAllByRole('listitem')).toHaveLength(12)
    expect(within(ladder).getByText('7 members')).toBeInTheDocument()
    expect(screen.getByLabelText('Top three').children).toHaveLength(3)
    expect(screen.getByText('Player 5')).toBeInTheDocument()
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
    vi.mocked(hooks.usePublicLeaderboard).mockReturnValue(q({ isPending: true }))
    vi.mocked(hooks.usePublicBigDrops).mockReturnValue(q({ isPending: true }))
    const { container } = renderPage()
    expect(container.querySelectorAll('[aria-busy="true"]')).toHaveLength(3)
  })

  it('shows retryable errors per section', () => {
    vi.mocked(hooks.usePublicRanks).mockReturnValue(q({ isError: true, error: new Error('x') }))
    vi.mocked(hooks.usePublicLeaderboard).mockReturnValue(
      q({ isError: true, error: new Error('x') }),
    )
    vi.mocked(hooks.usePublicBigDrops).mockReturnValue(q({ isError: true, error: new Error('x') }))
    renderPage()
    expect(screen.getByText(/couldn't load the rank ladder/i)).toBeInTheDocument()
    expect(screen.getByText(/couldn't load the leaderboard/i)).toBeInTheDocument()
    expect(screen.getAllByRole('button', { name: /try again/i })).toHaveLength(2)
    expect(document.getElementById('big-drops')).toBeNull()
    expect(screen.queryByText(/latest big drops/i)).toBeNull()
  })

  it('shows empty states', () => {
    vi.mocked(hooks.usePublicRanks).mockReturnValue(q({ data: { ranks: [] } }))
    vi.mocked(hooks.usePublicLeaderboard).mockReturnValue(q({ data: { entries: [] } }))
    renderPage()
    expect(screen.getByText('No ranks yet')).toBeInTheDocument()
    expect(screen.getByText('No one on the board yet')).toBeInTheDocument()
  })

  it('renders the three latest big drops under the leaderboard with a decorative ghost card', () => {
    renderPage()
    const list = screen.getByRole('list', { name: 'Latest big drops' })
    expect(within(list).getAllByRole('listitem')).toHaveLength(3)
    expect(within(list).getByText('Item 1')).toBeInTheDocument()
    expect(within(list).getByText(/× 3/)).toBeInTheDocument()
    expect(within(list).getAllByText('1.6B gp')).toHaveLength(3)
    expect(within(list).getByText('Looter 1')).toBeInTheDocument()
    expect(list.querySelectorAll('li[aria-hidden="true"]')).toHaveLength(1)
    expect(list.querySelector('img')?.getAttribute('src')).toBe('/api/public/items/1/icon')
    expect(list.querySelectorAll('img')[1]?.getAttribute('src')).toContain(
      'oldschool.runescape.wiki',
    )
    const leaderboard = document.getElementById('leaderboard')!
    expect(
      leaderboard.compareDocumentPosition(document.getElementById('big-drops')!) &
        Node.DOCUMENT_POSITION_FOLLOWING,
    ).toBeTruthy()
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
})
