import { QueryClientProvider } from '@tanstack/react-query'
import { render, screen, waitFor } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import { afterEach, describe, expect, it, vi } from 'vitest'
import type { GetUserResponse } from '@/api/types'
import { AuthContext, type AuthContextValue } from '@/auth/AuthContext'
import { ToastProvider } from '@/components/ui'
import { createQueryClient } from '@/lib/queryClient'
import { Component as DinkConfigPage } from './DinkConfigPage'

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
          <DinkConfigPage />
        </ToastProvider>
      </AuthContext.Provider>
    </QueryClientProvider>,
  )
}

afterEach(() => vi.unstubAllGlobals())

describe('DinkConfigPage', () => {
  it('refuses non-Owner staff without fetching', () => {
    const fetchMock = vi.fn()
    vi.stubGlobal('fetch', fetchMock)
    renderAs('Administrator')
    expect(screen.getByText(/only the owner/i)).toBeInTheDocument()
    expect(fetchMock).not.toHaveBeenCalled()
  })

  it('loads the config and rejects invalid JSON before sending', async () => {
    const fetchMock = vi
      .fn()
      .mockResolvedValue(
        new Response('{"a":1}', { status: 200, headers: { 'Content-Type': 'application/json' } }),
      )
    vi.stubGlobal('fetch', fetchMock)
    renderAs('Owner')

    const box = await screen.findByLabelText('Dink config JSON')
    expect(box).toHaveValue('{\n  "a": 1\n}')

    await userEvent.clear(box)
    await userEvent.type(box, 'nope')
    await userEvent.click(screen.getByRole('button', { name: 'Save config' }))

    expect(await screen.findByRole('alert')).toBeInTheDocument()
    await waitFor(() => expect(fetchMock).toHaveBeenCalledTimes(1))
  })
})
