import { QueryClientProvider } from '@tanstack/react-query'
import { render, screen, waitFor } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import { afterEach, describe, expect, it, vi } from 'vitest'
import type { GetUserResponse } from '@/api/types'
import { AuthContext, type AuthContextValue } from '@/auth/AuthContext'
import { ToastProvider } from '@/components/ui'
import { createQueryClient } from '@/lib/queryClient'
import { Component as DinkAdminPage } from './DinkAdminPage'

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
          <DinkAdminPage />
        </ToastProvider>
      </AuthContext.Provider>
    </QueryClientProvider>,
  )
}

const json = (body: unknown, status = 200) =>
  new Response(JSON.stringify(body), { status, headers: { 'Content-Type': 'application/json' } })

afterEach(() => vi.unstubAllGlobals())

describe('DinkAdminPage', () => {
  it('refuses non-Owner staff without fetching', () => {
    const fetchMock = vi.fn()
    vi.stubGlobal('fetch', fetchMock)
    renderAs('Administrator')
    expect(screen.getByText(/only the owner/i)).toBeInTheDocument()
    expect(fetchMock).not.toHaveBeenCalled()
  })

  it('loads the config, flags invalid JSON and does not send it', async () => {
    const fetchMock = vi.fn().mockResolvedValue(json({ a: 1 }))
    vi.stubGlobal('fetch', fetchMock)
    renderAs('SiteAdministrator')

    const box = await screen.findByLabelText('Dink config JSON')
    expect(box).toHaveValue('{\n  "a": 1\n}')
    expect(screen.getByRole('button', { name: 'Save config' })).toBeDisabled()

    await userEvent.clear(box)
    await userEvent.type(box, 'nope')
    expect(await screen.findByRole('alert')).toBeInTheDocument()
    expect(screen.getByRole('button', { name: 'Save config' })).toBeDisabled()

    await userEvent.click(screen.getByRole('button', { name: 'Revert to saved' }))
    expect(box).toHaveValue('{\n  "a": 1\n}')
    await waitFor(() => expect(fetchMock).toHaveBeenCalledTimes(1))
  })

  it('rotates the token after confirming and shows the ingest URL once', async () => {
    const fetchMock = vi.fn((url: string, init?: RequestInit) => {
      if (url.endsWith('/dink/config')) return Promise.resolve(json({}))
      if (url.endsWith('/dink/token/rotate') && init?.method === 'POST')
        return Promise.resolve(json({ token: 'abc123' }))
      return Promise.resolve(json({ exists: true, rotatedUtc: '2026-12-15T10:00:00Z' }))
    })
    vi.stubGlobal('fetch', fetchMock)
    renderAs('Owner')

    await userEvent.click(await screen.findByRole('tab', { name: 'Token' }))
    await userEvent.click(await screen.findByRole('button', { name: 'Rotate token' }))
    await userEvent.click(screen.getByRole('button', { name: 'Rotate' }))

    expect(await screen.findByLabelText('Ingest URL')).toHaveValue(
      `${window.location.origin}/api/dink/ingest/abc123`,
    )
  })

  it('shows Primary and overrides, and sends a type back to Primary', async () => {
    const fetchMock = vi.fn((url: string, init?: RequestInit) => {
      if (url.endsWith('/dink/config')) return Promise.resolve(json({}))
      if (init?.method === 'PUT') return Promise.resolve(new Response(null, { status: 204 }))
      return Promise.resolve(
        json({
          primary: { hasWebhook: true, webhookMasked: 'https://…/primary' },
          types: [
            {
              type: 'DEATH',
              label: 'Deaths',
              hasOverride: true,
              webhookMasked: 'https://…/abcd',
              drop: false,
            },
            { type: 'LOOT', label: 'Loot', hasOverride: false, webhookMasked: '', drop: false },
          ],
        }),
      )
    })
    vi.stubGlobal('fetch', fetchMock)
    renderAs('Owner')

    await userEvent.click(await screen.findByRole('tab', { name: 'Webhooks' }))
    expect(await screen.findByText('https://…/abcd')).toBeInTheDocument()
    expect(screen.getByText('https://…/primary')).toBeInTheDocument()
    expect(screen.getByText('Uses Primary', { selector: 'span' })).toBeInTheDocument()
    await userEvent.click(screen.getByRole('button', { name: 'Use Primary' }))
    await waitFor(() =>
      expect(fetchMock).toHaveBeenCalledWith(
        '/api/dink/routing/types/DEATH',
        expect.objectContaining({
          method: 'PUT',
          body: JSON.stringify({ webhookUrl: '', drop: false }),
        }),
      ),
    )
  })
})
