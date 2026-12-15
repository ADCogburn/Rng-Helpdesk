import { render, screen } from '@testing-library/react'
import { MemoryRouter } from 'react-router'
import { describe, expect, it } from 'vitest'
import type { GetUserResponse } from '@/api/types'
import { AuthContext, type AuthContextValue, type AuthStatus } from '@/auth/AuthContext'
import { AccountNavActions } from './AccountNavActions'

const member = (appRole: string) => ({ appRole }) as unknown as GetUserResponse

function renderWith(status: AuthStatus, user: GetUserResponse | null, path = '/') {
  render(
    <MemoryRouter initialEntries={[path]}>
      <AuthContext.Provider value={{ status, user } as AuthContextValue}>
        <AccountNavActions />
      </AuthContext.Provider>
    </MemoryRouter>,
  )
}

describe('AccountNavActions', () => {
  it('offers sign in to visitors', () => {
    renderWith('anonymous', null)
    expect(screen.getByRole('link', { name: 'Sign in' })).toHaveAttribute('href', '/login')
    expect(screen.queryByRole('link', { name: 'My profile' })).not.toBeInTheDocument()
  })

  it('shows an inert placeholder, not a link, while the session is loading', () => {
    renderWith('loading', null)
    expect(screen.queryByRole('link')).not.toBeInTheDocument()
    expect(screen.getByRole('status', { name: 'Checking sign-in' })).toBeInTheDocument()
  })

  it('links a signed-in member to their profile, without admin', () => {
    renderWith('authenticated', member('Member'))
    expect(screen.getByRole('link', { name: 'My profile' })).toHaveAttribute('href', '/me')
    expect(screen.queryByRole('link', { name: 'Admin' })).not.toBeInTheDocument()
    expect(screen.queryByRole('link', { name: 'Sign in' })).not.toBeInTheDocument()
  })

  it.each(['Administrator', 'DeputyOwner', 'Owner'])('links %s to admin', (role) => {
    renderWith('authenticated', member(role))
    expect(screen.getByRole('link', { name: 'Admin' })).toHaveAttribute('href', '/admin')
    expect(screen.getByRole('link', { name: 'My profile' })).toBeInTheDocument()
  })

  it('leaves out the profile link on the profile page', () => {
    renderWith('authenticated', member('Owner'), '/me')
    expect(screen.queryByRole('link', { name: 'My profile' })).not.toBeInTheDocument()
    expect(screen.getByRole('link', { name: 'Admin' })).toBeInTheDocument()
  })
})
