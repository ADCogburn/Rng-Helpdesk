import { render, screen } from '@testing-library/react'
import { createMemoryRouter, RouterProvider } from 'react-router'
import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest'
import { page } from '@/lib/staleChunk'
import { RouteError } from './RouteError'

function renderFailingRoute(error: Error) {
  const router = createMemoryRouter([
    {
      path: '/',
      ErrorBoundary: RouteError,
      lazy: () => Promise.reject(error),
    },
  ])
  render(<RouterProvider router={router} />)
}

const staleChunk = new TypeError(
  'Failed to fetch dynamically imported module: https://example.test/assets/AdminLayout-abc.js',
)

describe('RouteError', () => {
  let reload: ReturnType<typeof vi.spyOn>

  beforeEach(() => {
    sessionStorage.clear()
    vi.spyOn(console, 'error').mockImplementation(() => {})
    reload = vi.spyOn(page, 'reload').mockImplementation(() => {})
  })

  afterEach(() => {
    vi.restoreAllMocks()
  })

  it('reloads once when a lazy route chunk is missing after a deploy', async () => {
    renderFailingRoute(staleChunk)
    expect(await screen.findByRole('status')).toHaveTextContent('Loading the latest version')
    expect(reload).toHaveBeenCalledTimes(1)
  })

  it('offers a manual reload instead of looping if the chunk is still missing', async () => {
    sessionStorage.setItem('rng-stale-chunk-reload', String(Date.now()))
    renderFailingRoute(staleChunk)
    expect(await screen.findByText(/site was updated/i)).toBeInTheDocument()
    expect(reload).not.toHaveBeenCalled()
  })

  it('shows a generic message for other errors without reloading', async () => {
    renderFailingRoute(new Error('boom'))
    expect(await screen.findByRole('heading', { name: 'Something went wrong' })).toBeInTheDocument()
    expect(reload).not.toHaveBeenCalled()
  })
})
