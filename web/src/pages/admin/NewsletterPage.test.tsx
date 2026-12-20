import { QueryClientProvider } from '@tanstack/react-query'
import { render, screen, waitFor } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import { afterEach, describe, expect, it, vi } from 'vitest'
import type { GetUserResponse } from '@/api/types'
import { AuthContext, type AuthContextValue } from '@/auth/AuthContext'
import { ToastProvider } from '@/components/ui'
import { createQueryClient } from '@/lib/queryClient'
import { Component as NewsletterPage } from './NewsletterPage'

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
          <NewsletterPage />
        </ToastProvider>
      </AuthContext.Provider>
    </QueryClientProvider>,
  )
}

const json = (body: unknown, status = 200) =>
  new Response(JSON.stringify(body), { status, headers: { 'Content-Type': 'application/json' } })

const newsletter = (over: object = {}) => ({
  month: '2026-11-01',
  title: 'RNG Helpdesk News, November 2026',
  body: '# Highlights\n\n## Events\n- **Slayer Sprint** (Bossing)',
  status: 'Draft',
  createdUtc: '2026-12-01T00:10:00Z',
  editedUtc: null,
  postedUtc: null,
  postedBy: null,
  ...over,
})

function stubApi(detail: object) {
  const fetchMock = vi.fn(async (url: string, init?: RequestInit) => {
    if (init?.method === 'PUT' || init?.method === 'POST')
      return new Response(null, { status: 204 })
    if (url.endsWith('/newsletters'))
      return json({
        enabled: true,
        items: [{ month: '2026-11-01', title: 'x', status: 'Draft', postedUtc: null }],
      })
    return json(detail)
  })
  vi.stubGlobal('fetch', fetchMock)
  return fetchMock
}

afterEach(() => vi.unstubAllGlobals())

describe('NewsletterPage', () => {
  it('refuses non-Owner staff without fetching', () => {
    const fetchMock = vi.fn()
    vi.stubGlobal('fetch', fetchMock)
    renderAs('Administrator')
    expect(screen.getByText(/only the owner/i)).toBeInTheDocument()
    expect(fetchMock).not.toHaveBeenCalled()
  })

  it('shows the draft with a preview and posts it after confirming', async () => {
    const fetchMock = stubApi(newsletter())
    renderAs('Owner')

    expect(await screen.findByLabelText('Title')).toHaveValue('RNG Helpdesk News, November 2026')
    expect(screen.getByText('Slayer Sprint')).toBeInTheDocument() // preview of the bold span

    await userEvent.click(screen.getByRole('button', { name: /submit to discord/i }))
    await userEvent.click(await screen.findByRole('button', { name: /^post$/i }))

    await waitFor(() => {
      const post = fetchMock.mock.calls.find(
        ([url, init]) => init?.method === 'POST' && String(url).endsWith('/post'),
      )
      expect(post).toBeTruthy()
    })
  })

  it('is read-only once posted', async () => {
    stubApi(newsletter({ status: 'Posted', postedUtc: '2026-12-02T10:00:00Z', postedBy: 'Stegas' }))
    renderAs('Owner')

    expect(await screen.findByLabelText('Title')).toBeDisabled()
    expect(screen.getByLabelText('Text')).toBeDisabled()
    expect(screen.queryByRole('button', { name: /submit to discord/i })).not.toBeInTheDocument()
    expect(screen.getByText(/read-only/i)).toBeInTheDocument()
  })

  it('blocks submit when the text is over the Discord limit', async () => {
    stubApi(newsletter({ body: 'a'.repeat(4097) }))
    renderAs('Owner')

    expect(await screen.findByRole('alert')).toHaveTextContent(/too long/i)
    expect(screen.getByRole('button', { name: /submit to discord/i })).toBeDisabled()
  })
})
