import { QueryClientProvider } from '@tanstack/react-query'
import { render, screen, within } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import { createMemoryRouter, RouterProvider } from 'react-router'
import { afterEach, beforeAll, beforeEach, describe, expect, it, vi } from 'vitest'
import type { AppRole, GetUserResponse } from '@/api/types'
import { ToastProvider } from '@/components/ui'
import { createQueryClient } from '@/lib/queryClient'
import { routes } from '@/router'
import {
  canDemote,
  cumulativePoints,
  canPromote,
  isSelf,
  validatePointsForm,
  validateRsn,
} from './rules'

function member(id: string, appRole: AppRole = 'Member', over: Partial<GetUserResponse> = {}) {
  return {
    id,
    appRole,
    clanPoints: 100,
    rank: { id: 1, name: 'Bronze' },
    isActive: true,
    dateCreated: '2026-01-01T00:00:00Z',
    discordAccount: { discordId: id, username: `user${id}` },
    runescapeAccounts: [{ username: `Rsn${id}` }],
    ...over,
  } as GetUserResponse
}

describe('rules', () => {
  it('validates the points form', () => {
    expect(validatePointsForm('50', 'Event win')).toEqual({ points: 50, reason: 'Event win' })
    for (const bad of ['', '0', '-5', '1.5', 'abc', '1e3'])
      expect(validatePointsForm(bad, 'r').pointsError).toBeTruthy()
    expect(validatePointsForm('5', '   ').reasonError).toBeTruthy()
  })

  it('validates RSNs', () => {
    expect(validateRsn('Zezima')).toBeUndefined()
    expect(validateRsn('Iron-Man 1')).toBeUndefined()
    for (const bad of ['', ' lead', 'trail ', 'waytoolongname1', 'bad_char'])
      expect(validateRsn(bad)).toBeTruthy()
  })

  it('applies role rules and the self check', () => {
    expect(canPromote('Member')).toBe(true)
    expect(['Administrator', 'DeputyOwner', 'Owner'].some((r) => canPromote(r as AppRole))).toBe(
      false,
    )
    expect(canDemote('Administrator')).toBe(true)
    expect(['Member', 'Owner', 'SiteAdministrator'].some((r) => canDemote(r as AppRole))).toBe(
      false,
    )
    expect(isSelf('1', '1')).toBe(true)
    expect(isSelf('1', '2')).toBe(false)
  })

  it('builds cumulative points oldest first', () => {
    const pts = cumulativePoints([
      { delta: -10, reason: 'b', occurredAt: '2026-02-01T00:00:00Z' },
      { delta: 50, reason: 'a', occurredAt: '2026-01-01T00:00:00Z' },
    ])
    expect(pts.map((p) => p.total)).toEqual([50, 40])
  })
})

describe('member detail page', () => {
  let viewer = member('99', 'Owner')
  let resetResponse: () => Response = () => new Response()
  let target: GetUserResponse
  let history: unknown[] = []

  // Routes are lazy; warm the module cache so the first test isn't racing the 1s findBy timeout
  // while these chunks load under a full parallel run.
  beforeAll(async () => {
    await Promise.all([
      import('@/pages/RootLayout'),
      import('@/auth/AuthLayout'),
      import('@/pages/admin/AdminLayout'),
      import('@/pages/admin/MemberDetailPage'),
    ])
  })
  beforeEach(() => {
    localStorage.clear()
    viewer = member('99', 'Owner')
    history = []
    resetResponse = () =>
      json({ temporaryPassword: 'Temp-Pass-123', signInName: 'x', directMessageSent: false })
  })
  afterEach(() => {
    localStorage.clear()
    vi.unstubAllGlobals()
  })

  const json = (body: unknown, status = 200) => new Response(JSON.stringify(body), { status })

  function renderPage(path: string) {
    localStorage.setItem('rng-token', 'tok')
    vi.stubGlobal(
      'fetch',
      vi.fn(async (url: string, init?: RequestInit) => {
        const u = String(url)
        if (u.endsWith(`/admin/${target.id}/reset-password`) && init?.method === 'POST')
          return resetResponse()
        if (u.endsWith('/auth/me')) return json(viewer)
        if (u.endsWith(`/users/${target.id}`)) return json(target)
        if (u.endsWith(`/admin/${target.id}/sign-in-name`))
          return json({ userId: target.id, signInName: `login${target.id}`, history })
        return json('Not found.', 404)
      }),
    )
    render(
      <QueryClientProvider client={createQueryClient()}>
        <ToastProvider>
          <RouterProvider router={createMemoryRouter(routes, { initialEntries: [path] })} />
        </ToastProvider>
      </QueryClientProvider>,
    )
  }

  it('offers promote for a Member but not demote', async () => {
    target = member('5')
    renderPage('/admin/members/5')
    expect(await screen.findByRole('button', { name: /Promote to Administrator/ })).toBeEnabled()
    expect(screen.queryByRole('button', { name: /Demote/ })).not.toBeInTheDocument()
  })

  it('offers demote for an Administrator but not promote', async () => {
    target = member('5', 'Administrator')
    renderPage('/admin/members/5')
    expect(await screen.findByRole('button', { name: /Demote to Member/ })).toBeEnabled()
    expect(screen.queryByRole('button', { name: /Promote/ })).not.toBeInTheDocument()
  })

  it('offers no role change for an Owner', async () => {
    target = member('5', 'Owner')
    renderPage('/admin/members/5')
    expect(await screen.findByRole('button', { name: 'Deactivate' })).toBeInTheDocument()
    expect(screen.queryByRole('button', { name: /Promote|Demote/ })).not.toBeInTheDocument()
  })

  it('disables destructive actions on your own account', async () => {
    target = member('99', 'Administrator')
    renderPage('/admin/members/99')
    expect(await screen.findByRole('button', { name: /Demote to Member/ })).toBeDisabled()
    expect(screen.getByRole('button', { name: 'Deactivate' })).toBeDisabled()
    expect(screen.getByText(/can't do this to your own account/)).toBeInTheDocument()
  })

  it('shows points form validation errors without calling the API', async () => {
    target = member('5')
    renderPage('/admin/members/5')
    await userEvent.type(await screen.findByLabelText(/^Points/), '-3')
    await userEvent.click(screen.getByRole('button', { name: 'Add points' }))
    expect(await screen.findByText('Enter a positive whole number.')).toBeInTheDocument()
    expect(screen.getByText('A reason is required.')).toBeInTheDocument()
  })

  it('shows the username, its history, and a change form for a member ranked below', async () => {
    target = member('5')
    history = [
      {
        oldSignInName: 'rsn5',
        newSignInName: 'login5',
        changedByUserId: '99',
        changedByName: 'owner',
        changedAt: '2026-03-01T00:00:00Z',
      },
    ]
    renderPage('/admin/members/5')
    expect(await screen.findByTestId('member-sign-in-name')).toHaveTextContent('login5')
    expect(screen.getByRole('button', { name: 'Change sign-in name' })).toBeInTheDocument()
    expect(screen.getByText(/by owner/)).toBeInTheDocument()
  })

  it('hides the sign-in name change form for a member of the same rank', async () => {
    viewer = member('99', 'Administrator')
    target = member('5', 'Administrator')
    renderPage('/admin/members/5')
    expect(await screen.findByTestId('member-sign-in-name')).toHaveTextContent('login5')
    expect(screen.queryByRole('button', { name: 'Change sign-in name' })).not.toBeInTheDocument()
    expect(
      screen.getByText(/only change the sign-in name of members ranked below you/),
    ).toBeInTheDocument()
  })

  it('checks the new sign-in name before calling the API', async () => {
    target = member('5')
    renderPage('/admin/members/5')
    await screen.findByTestId('member-sign-in-name')
    await userEvent.type(screen.getByLabelText('New sign-in name'), 'no!')
    await userEvent.click(screen.getByRole('button', { name: 'Change sign-in name' }))
    expect(await screen.findByText(/Use only letters/)).toBeInTheDocument()
  })

  it('resets the password of a member ranked below after confirming, showing it once', async () => {
    target = member('5')
    renderPage('/admin/members/5')
    await userEvent.click(await screen.findByRole('button', { name: 'Reset password' }))
    const dialog = await screen.findByRole('dialog')
    await userEvent.click(within(dialog).getByRole('button', { name: 'Reset password' }))
    expect(await screen.findByText('Temp-Pass-123')).toBeInTheDocument()
    expect(screen.getByText(/will not be shown again/)).toBeInTheDocument()
    expect(screen.queryByRole('button', { name: 'Reset password' })).not.toBeInTheDocument()
  })

  it('does not show the password when it was DMed to the member', async () => {
    target = member('5')
    resetResponse = () =>
      json({ temporaryPassword: null, signInName: 'x', directMessageSent: true })
    renderPage('/admin/members/5')
    await userEvent.click(await screen.findByRole('button', { name: 'Reset password' }))
    const dialog = await screen.findByRole('dialog')
    await userEvent.click(within(dialog).getByRole('button', { name: 'Reset password' }))
    expect(await screen.findByRole('status')).toHaveTextContent(/sent to the member on Discord/)
    expect(screen.queryByText('Temp-Pass-123')).not.toBeInTheDocument()
  })

  it('shows the error when the password reset fails', async () => {
    target = member('5')
    resetResponse = () => json('You can only reset the password of members ranked below you.', 400)
    renderPage('/admin/members/5')
    await userEvent.click(await screen.findByRole('button', { name: 'Reset password' }))
    const dialog = await screen.findByRole('dialog')
    await userEvent.click(within(dialog).getByRole('button', { name: 'Reset password' }))
    expect(await screen.findByRole('alert')).toHaveTextContent(/ranked below you/)
  })

  it('hides the password reset for a member of the same rank', async () => {
    viewer = member('99', 'Administrator')
    target = member('5', 'Administrator')
    renderPage('/admin/members/5')
    await screen.findByTestId('member-sign-in-name')
    expect(screen.queryByRole('button', { name: 'Reset password' })).not.toBeInTheDocument()
    expect(
      screen.getByText(/only reset the password of members ranked below you/),
    ).toBeInTheDocument()
  })

  it('shows a friendly not-found state with a link back', async () => {
    target = member('5')
    renderPage('/admin/members/404')
    expect(await screen.findByRole('heading', { name: 'Member not found' })).toBeInTheDocument()
    expect(screen.getByRole('link', { name: 'Back to Members' })).toHaveAttribute(
      'href',
      '/admin/members',
    )
  })
})
