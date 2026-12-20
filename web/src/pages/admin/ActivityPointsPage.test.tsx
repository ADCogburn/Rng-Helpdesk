import { QueryClientProvider } from '@tanstack/react-query'
import { render, screen, waitFor } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import { afterEach, describe, expect, it, vi } from 'vitest'
import type { GetUserResponse } from '@/api/types'
import { AuthContext, type AuthContextValue } from '@/auth/AuthContext'
import { ToastProvider } from '@/components/ui'
import { createQueryClient } from '@/lib/queryClient'
import { Component as ActivityPointsPage } from './ActivityPointsPage'

function renderAs(appRole: string) {
  render(
    <QueryClientProvider client={createQueryClient()}>
      <AuthContext.Provider
        value={
          {
            status: 'authenticated',
            user: { appRole } as unknown as GetUserResponse,
          } as AuthContextValue
        }
      >
        <ToastProvider>
          <ActivityPointsPage />
        </ToastProvider>
      </AuthContext.Provider>
    </QueryClientProvider>,
  )
}

const json = (body: unknown, status = 200) =>
  new Response(JSON.stringify(body), { status, headers: { 'Content-Type': 'application/json' } })

afterEach(() => vi.unstubAllGlobals())

describe('ActivityPointsPage', () => {
  it('refuses non-Owner staff without fetching', () => {
    const fetchMock = vi.fn()
    vi.stubGlobal('fetch', fetchMock)
    renderAs('Administrator')
    expect(screen.getByText(/only the owner/i)).toBeInTheDocument()
    expect(fetchMock).not.toHaveBeenCalled()
  })

  it('loads the settings and saves an edit', async () => {
    const fetchMock = vi.fn(async (_url: string, init?: RequestInit) =>
      init?.method === 'PUT'
        ? new Response(null, { status: 204 })
        : json({ minimumXp: 150000, points: 5, updatedBy: null, updatedUtc: null }),
    )
    vi.stubGlobal('fetch', fetchMock)
    renderAs('Owner')

    const xp = await screen.findByLabelText(/minimum xp/i)
    expect(xp).toHaveValue('150000')
    await userEvent.clear(xp)
    await userEvent.type(xp, '200000')
    await userEvent.click(screen.getByRole('button', { name: /save/i }))

    await waitFor(() => {
      const put = fetchMock.mock.calls.find(([, init]) => init?.method === 'PUT')
      expect(put).toBeDefined()
      expect(JSON.parse(String(put![1]!.body))).toEqual({ minimumXp: 200000, points: 5 })
    })
  })

  it('blocks values below 1', async () => {
    vi.stubGlobal(
      'fetch',
      vi.fn(async () => json({ minimumXp: 150000, points: 5, updatedBy: null, updatedUtc: null })),
    )
    renderAs('Owner')
    const points = await screen.findByLabelText(/clan points awarded/i)
    await userEvent.clear(points)
    await userEvent.type(points, '0')
    expect(screen.getByText(/whole number, 1 or more/i)).toBeInTheDocument()
    expect(screen.getByRole('button', { name: /save/i })).toBeDisabled()
  })
})
