import { QueryClientProvider } from '@tanstack/react-query'
import { render, screen, waitFor } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import { MemoryRouter } from 'react-router'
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
      <MemoryRouter>
        <ToastProvider>
          <PageEditor page={page()} onDone={onDone} />
        </ToastProvider>
      </MemoryRouter>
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
