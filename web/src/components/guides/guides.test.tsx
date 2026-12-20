import { QueryClientProvider } from '@tanstack/react-query'
import { render, screen, waitFor } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import { Link, MemoryRouter, RouterProvider, createMemoryRouter } from 'react-router'
import { afterEach, describe, expect, it, vi } from 'vitest'
import type { GuidePageResponse } from '@/api/types'
import { ToastProvider } from '@/components/ui'
import { createQueryClient } from '@/lib/queryClient'
import { Markdown } from './Markdown'
import { PageEditor } from './PageEditor'

const json = (body: unknown, status = 200) =>
  new Response(JSON.stringify(body), { status, headers: { 'Content-Type': 'application/json' } })

const page = (over: Partial<GuidePageResponse> = {}): GuidePageResponse => ({
  id: 7,
  name: 'Fishing',
  kind: 'Concept',
  sectionId: null,
  sectionName: null,
  locked: false,
  archived: false,
  version: 1,
  body: 'Use a rod.',
  author: 'Zezima',
  editedUtc: '2026-12-20T12:00:00Z',
  canEdit: true,
  canAdmin: false,
  linkedFrom: [],
  ...over,
})

function renderEditor(onDone = vi.fn()) {
  render(
    <QueryClientProvider client={createQueryClient()}>
      <RouterProvider
        router={createMemoryRouter([
          {
            path: '/',
            element: (
              <ToastProvider>
                <PageEditor page={page()} onDone={onDone} />
                <Link to="/elsewhere">Leave</Link>
              </ToastProvider>
            ),
          },
          { path: '/elsewhere', element: <p>Elsewhere</p> },
        ])}
      />
    </QueryClientProvider>,
  )
  return onDone
}

afterEach(() => vi.unstubAllGlobals())

describe('Markdown', () => {
  it('shows raw HTML as text instead of rendering it', () => {
    const { container } = render(
      <MemoryRouter>
        <Markdown>{'Hello <script>alert(1)</script> **bold**'}</Markdown>
      </MemoryRouter>,
    )
    expect(container.querySelector('script')).toBeNull()
    expect(container.querySelector('strong')).toHaveTextContent('bold')
  })
})

describe('PageEditor', () => {
  it('asks before leaving with unsaved changes, and not when nothing changed', async () => {
    vi.stubGlobal(
      'fetch',
      vi.fn(async () => json(page())),
    )
    renderEditor()
    const user = userEvent.setup()
    await user.type(screen.getByLabelText('Page text (markdown)'), ' more')
    await user.click(screen.getByRole('link', { name: 'Leave' }))
    expect(screen.getByRole('dialog', { name: 'Unsaved changes' })).toBeInTheDocument()
    await user.click(screen.getByRole('button', { name: 'Keep editing' }))
    expect(screen.queryByRole('dialog')).toBeNull()
    await user.click(screen.getByRole('link', { name: 'Leave' }))
    await user.click(screen.getByRole('button', { name: 'Discard' }))
    expect(await screen.findByText('Elsewhere')).toBeInTheDocument()
  })

  it('navigates freely when nothing changed', async () => {
    vi.stubGlobal(
      'fetch',
      vi.fn(async () => json(page())),
    )
    renderEditor()
    await userEvent.click(screen.getByRole('link', { name: 'Leave' }))
    expect(await screen.findByText('Elsewhere')).toBeInTheDocument()
  })

  it('on a stale save shows the newer text and keeps the member text in the box', async () => {
    const fetchMock = vi.fn(async (_url: string, init?: RequestInit) =>
      init?.method === 'PUT'
        ? new Response('Someone saved this page.', { status: 409 })
        : json(page({ version: 2, body: 'Their text.', author: 'Iron Bob' })),
    )
    vi.stubGlobal('fetch', fetchMock)
    const onDone = renderEditor()
    const user = userEvent.setup()

    const box = screen.getByLabelText('Page text (markdown)')
    await user.clear(box)
    await user.type(box, 'My text.')
    await user.click(screen.getByRole('button', { name: 'Save' }))

    expect(await screen.findByRole('alert')).toHaveTextContent(/someone saved this page/i)
    expect(screen.getByText('Their text.')).toBeInTheDocument()
    expect(screen.getByLabelText('Page text (markdown)')).toHaveValue('My text.')
    expect(onDone).not.toHaveBeenCalled()

    // Saving again builds on the newer version.
    fetchMock.mockImplementation(
      async () => new Response(JSON.stringify(page({ version: 3 })), { status: 200 }),
    )
    await user.click(screen.getByRole('button', { name: 'Save' }))
    await waitFor(() => expect(onDone).toHaveBeenCalled())
    const put = fetchMock.mock.calls.filter(([, i]) => i?.method === 'PUT').at(-1)!
    expect(JSON.parse(put[1]!.body as string).baseVersion).toBe(2)
  })
})

describe('Markdown wiki links', () => {
  const pages = [{ id: 4, name: 'Door altar', kind: 'Concept' as const }]

  it('links an existing page and marks a missing one red', async () => {
    const onCreate = vi.fn()
    render(
      <MemoryRouter>
        <Markdown wiki={{ pages, onCreate }}>
          {'See [[door ALTAR]] and [[Kril|the boss]].'}
        </Markdown>
      </MemoryRouter>,
    )
    expect(screen.getByRole('link', { name: 'door ALTAR' })).toHaveAttribute('href', '/guides/4')
    await userEvent.click(screen.getByRole('button', { name: 'the boss' }))
    expect(onCreate).toHaveBeenCalledWith('Kril')
  })

  it("shows a missing link as plain red text when the member can't create pages", () => {
    render(
      <MemoryRouter>
        <Markdown wiki={{ pages }}>{'[[Kril]]'}</Markdown>
      </MemoryRouter>,
    )
    expect(screen.queryByRole('button')).toBeNull()
    expect(screen.getByText('Kril')).toHaveClass('text-danger')
  })
})

describe('PageEditor links', () => {
  it('closes [[ and completes a suggested link', async () => {
    vi.stubGlobal(
      'fetch',
      vi.fn(async (url: string) =>
        String(url).endsWith('/guides/names')
          ? json({ pages: [{ id: 4, name: 'Door altar', kind: 'Concept' }] })
          : json({}),
      ),
    )
    renderEditor()
    const user = userEvent.setup()
    const box = screen.getByLabelText('Page text (markdown)')
    await user.clear(box)
    await user.type(box, 'Try [[[[do') // user-event writes "[[" as one "["
    expect(box).toHaveValue('Try [[do]]')

    await user.click(await screen.findByRole('button', { name: /Door altar/ }))
    expect(box).toHaveValue('Try [[Door altar]]')
  })
})

describe('PageEditor create from a link', () => {
  it('offers to create a page for a name that does not exist yet', async () => {
    vi.stubGlobal(
      'fetch',
      vi.fn(async (url: string) =>
        String(url).endsWith('/guides/names') ? json({ pages: [] }) : json({}),
      ),
    )
    renderEditor()
    const user = userEvent.setup()
    const box = screen.getByLabelText('Page text (markdown)')
    await user.clear(box)
    await user.type(box, 'See [[[[Door altar')

    await user.click(await screen.findByRole('button', { name: /Create “Door altar”/ }))
    expect(await screen.findByLabelText(/^Name/)).toHaveValue('Door altar')
    expect(screen.getByRole('option', { name: /Concept/ })).toBeInTheDocument()
  })
})
