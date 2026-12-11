import { QueryClientProvider } from '@tanstack/react-query'
import { render, screen } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest'
import { ToastProvider } from '@/components/ui'
import { createQueryClient } from '@/lib/queryClient'
import { SignInNameCard } from './SignInNameCard'

const json = (body: unknown, status = 200) => new Response(JSON.stringify(body), { status })

describe('SignInNameCard', () => {
  let name = 'proto'
  let fetchMock: ReturnType<typeof vi.fn>

  beforeEach(() => {
    localStorage.setItem('rng-token', 'tok')
    name = 'proto'
    fetchMock = vi.fn(async (url: string, init?: RequestInit) => {
      if (String(url).endsWith('/auth/sign-in-name') && init?.method === 'PUT') {
        const body = JSON.parse(String(init.body)) as {
          currentPassword: string
          newSignInName: string
        }
        if (body.currentPassword !== 'right') return json('Current password is incorrect.', 400)
        name = body.newSignInName
        return new Response(null, { status: 204 })
      }
      if (String(url).endsWith('/auth/sign-in-name')) return json({ signInName: name })
      return json('Not found.', 404)
    })
    vi.stubGlobal('fetch', fetchMock)
  })
  afterEach(() => {
    localStorage.clear()
    vi.unstubAllGlobals()
  })

  function renderCard() {
    render(
      <QueryClientProvider client={createQueryClient()}>
        <ToastProvider>
          <SignInNameCard />
        </ToastProvider>
      </QueryClientProvider>,
    )
  }

  async function submit(newName: string, password: string) {
    await userEvent.click(await screen.findByRole('button', { name: 'Change username' }))
    if (newName) await userEvent.type(screen.getByLabelText(/New username/), newName)
    if (password) await userEvent.type(screen.getByLabelText(/Current password/), password)
    await userEvent.click(screen.getByRole('button', { name: 'Save username' }))
  }

  it('shows the current username', async () => {
    renderCard()
    expect(await screen.findByTestId('sign-in-name')).toHaveTextContent('proto')
  })

  it('changes the username with the current password', async () => {
    renderCard()
    await submit(' ProtoHusky ', 'right')
    expect(await screen.findByTestId('sign-in-name')).toHaveTextContent('ProtoHusky')
    expect(screen.queryByLabelText(/New username/)).not.toBeInTheDocument()
  })

  it("shows the API's error for a wrong password", async () => {
    renderCard()
    await submit('ProtoHusky', 'wrong')
    expect(await screen.findByRole('alert')).toHaveTextContent('Current password is incorrect.')
  })

  it('validates before calling the API', async () => {
    renderCard()
    await submit('ab', '')
    expect(await screen.findByText(/Use 3–24 characters/)).toBeInTheDocument()
    expect(screen.getByText('Enter your current password.')).toBeInTheDocument()
    expect(fetchMock).not.toHaveBeenCalledWith(
      expect.anything(),
      expect.objectContaining({ method: 'PUT' }),
    )
  })
})
