import { QueryClientProvider } from '@tanstack/react-query'
import { render, screen } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import { MemoryRouter } from 'react-router'
import { afterEach, describe, expect, it, vi } from 'vitest'
import { createQueryClient } from '@/lib/queryClient'
import { Component as RecentChangesPage } from './RecentChangesPage'

const rows = [
  {
    userId: '1',
    name: 'Zezima',
    delta: 5,
    reason: 'monthly activity, November 2026',
    source: 'Activity',
    occurredAt: '2026-12-01T00:10:00Z',
    rankBefore: { id: 1, name: 'Bronze' },
    rankAfter: { id: 2, name: 'Iron' },
  },
  {
    userId: '2',
    name: 'Lynx Titan',
    delta: 20,
    reason: 'Event: Bossing race (1st)',
    source: 'Event',
    occurredAt: '2026-12-02T00:10:00Z',
    rankBefore: null,
    rankAfter: null,
  },
]

afterEach(() => vi.unstubAllGlobals())

describe('RecentChangesPage', () => {
  it('lists changes and filters by source', async () => {
    vi.stubGlobal(
      'fetch',
      vi.fn(
        async () =>
          new Response(JSON.stringify(rows), {
            status: 200,
            headers: { 'Content-Type': 'application/json' },
          }),
      ),
    )
    render(
      <QueryClientProvider client={createQueryClient()}>
        <MemoryRouter>
          <RecentChangesPage />
        </MemoryRouter>
      </QueryClientProvider>,
    )
    expect(await screen.findByText('Zezima')).toBeInTheDocument()
    expect(screen.getByText('Bronze → Iron')).toBeInTheDocument()
    await userEvent.click(screen.getByRole('button', { name: 'Events / competitions' }))
    expect(screen.queryByText('Zezima')).not.toBeInTheDocument()
    expect(screen.getByText('Lynx Titan')).toBeInTheDocument()
  })
})
