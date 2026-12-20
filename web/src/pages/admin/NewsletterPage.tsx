import { useState } from 'react'
import { errorMessage } from '@/api/errors'
import {
  useNewsletter,
  useNewsletters,
  usePostNewsletter,
  useSaveNewsletter,
  type Newsletter,
  type NewsletterSummary,
} from '@/api/hooks/admin'
import { useAuth } from '@/auth'
import { hasOwnerAccess } from '@/auth/roles'
import {
  Badge,
  Button,
  Card,
  ConfirmDialog,
  EmptyState,
  ErrorState,
  Input,
  PageHeader,
  Skeleton,
  Textarea,
  useToast,
} from '@/components/ui'
import { cn } from '@/lib/cn'
import { NewsletterPreview } from './NewsletterPreview'

/** Discord's limits for one embed. */
const MAX_POST = 4096
const MAX_TITLE = 256

const monthLabel = (month: string) =>
  new Date(`${month}T00:00:00Z`).toLocaleDateString(undefined, {
    month: 'long',
    year: 'numeric',
    timeZone: 'UTC',
  })

function Editor({ newsletter }: { newsletter: Newsletter }) {
  const toast = useToast()
  const save = useSaveNewsletter(newsletter.month)
  const post = usePostNewsletter(newsletter.month)
  const [title, setTitle] = useState(newsletter.title)
  const [body, setBody] = useState(newsletter.body)
  const [confirming, setConfirming] = useState(false)
  const posted = newsletter.status === 'Posted'
  const dirty = title !== newsletter.title || body !== newsletter.body
  const tooLong = body.length > MAX_POST
  const titleInvalid = title.trim() === '' || title.length > MAX_TITLE

  const saveDraft = () =>
    save.mutate(
      { title, body },
      {
        onSuccess: () => toast.success('Draft saved.'),
        onError: (err) => toast.error(errorMessage(err)),
      },
    )

  // Submit posts what is saved, so a pending edit is saved first.
  const submit = () => {
    const run = () =>
      post.mutate(undefined, {
        onSuccess: () => {
          setConfirming(false)
          toast.success('Posted to Discord.')
        },
        onError: (err) => {
          setConfirming(false)
          toast.error(errorMessage(err))
        },
      })
    if (!dirty) return run()
    save.mutate(
      { title, body },
      { onSuccess: run, onError: (err) => (setConfirming(false), toast.error(errorMessage(err))) },
    )
  }

  return (
    <div className="grid gap-4 lg:grid-cols-2">
      <Card className="space-y-3">
        {posted ? (
          <p className="bg-success/10 text-success rounded-md p-2 text-sm">
            Posted{newsletter.postedBy ? ` by ${newsletter.postedBy}` : ''}
            {newsletter.postedUtc ? ` on ${new Date(newsletter.postedUtc).toLocaleString()}` : ''}.
            Read-only: it can't be edited or posted again.
          </p>
        ) : (
          <p className="bg-warning/10 text-warning rounded-md p-2 text-sm">
            A draft made automatically from last month's data. Edit it, then submit to post it to
            Discord.
          </p>
        )}
        <Input
          aria-label="Title"
          value={title}
          disabled={posted}
          invalid={titleInvalid}
          onChange={(e) => setTitle(e.target.value)}
        />
        <div className="relative">
          <span
            className={cn(
              'absolute -top-5 right-0 text-xs',
              tooLong ? 'text-danger' : 'text-muted',
            )}
          >
            {body.length.toLocaleString()} / {MAX_POST.toLocaleString()}
          </span>
          <Textarea
            aria-label="Text"
            rows={18}
            className="font-mono text-sm"
            value={body}
            disabled={posted}
            invalid={tooLong}
            onChange={(e) => setBody(e.target.value)}
          />
        </div>
        {tooLong && (
          <p role="alert" className="text-danger text-sm">
            Too long for one Discord post (max {MAX_POST.toLocaleString()} characters). Shorten it
            to submit.
          </p>
        )}
        {!posted && (
          <div className="flex gap-2">
            <Button
              variant="secondary"
              onClick={saveDraft}
              loading={save.isPending && !confirming}
              disabled={!dirty || titleInvalid}
            >
              Save draft
            </Button>
            <Button onClick={() => setConfirming(true)} disabled={tooLong || titleInvalid}>
              Submit to Discord
            </Button>
          </div>
        )}
      </Card>
      <div>
        <h2 className="mb-2 text-sm font-semibold">Discord preview</h2>
        <NewsletterPreview title={title} body={body} />
      </div>
      <ConfirmDialog
        open={confirming}
        title="Post to Discord?"
        description="This posts the newsletter to the news channel. After that it is read-only."
        confirmLabel="Post"
        loading={post.isPending || save.isPending}
        onConfirm={submit}
        onCancel={() => setConfirming(false)}
      />
    </div>
  )
}

function Selected({ month }: { month: string }) {
  const query = useNewsletter(month)
  if (query.isPending) return <Skeleton className="h-96" />
  if (query.isError)
    return (
      <ErrorState
        error={query.error}
        title="Couldn't load the newsletter"
        onRetry={() => query.refetch()}
      />
    )
  // Keyed by month and last save so the form restarts from the stored text.
  return (
    <Editor
      key={`${query.data.month}:${query.data.editedUtc}:${query.data.status}`}
      newsletter={query.data}
    />
  )
}

function List({
  items,
  selected,
  onSelect,
}: {
  items: NewsletterSummary[]
  selected: string | null
  onSelect: (m: string) => void
}) {
  return (
    <nav aria-label="Newsletters" className="space-y-1">
      {items.map((n) => (
        <button
          key={n.month}
          type="button"
          onClick={() => onSelect(n.month)}
          aria-current={n.month === selected}
          className={cn(
            'hover:bg-raised flex w-full items-center justify-between rounded-md px-3 py-2 text-left text-sm',
            n.month === selected && 'bg-raised',
          )}
        >
          {monthLabel(n.month)}
          <Badge tone={n.status === 'Posted' ? 'success' : 'warning'}>{n.status}</Badge>
        </button>
      ))}
    </nav>
  )
}

function Newsletters() {
  const list = useNewsletters()
  const [chosen, setChosen] = useState<string | null>(null)

  if (list.isPending) return <Skeleton className="h-64" />
  if (list.isError)
    return (
      <ErrorState
        error={list.error}
        title="Couldn't load the newsletters"
        onRetry={() => list.refetch()}
      />
    )

  const { enabled, items } = list.data
  const selected = chosen ?? items[0]?.month ?? null

  return (
    <div className="space-y-4">
      {!enabled && (
        <p className="bg-warning/10 text-warning rounded-md p-3 text-sm">
          No news channel is set up (DISCORD_NEWS_CHANNEL_ID), so new drafts aren't created and
          nothing can be posted.
        </p>
      )}
      {items.length === 0 ? (
        <EmptyState
          title="No newsletters yet"
          description="A draft for the month just ended is created automatically within an hour of the 1st."
        />
      ) : (
        <div className="grid gap-4 md:grid-cols-[14rem_1fr]">
          <List items={items} selected={selected} onSelect={setChosen} />
          {selected && <Selected month={selected} />}
        </div>
      )}
    </div>
  )
}

export function Component() {
  const { user } = useAuth()
  return (
    <>
      <PageHeader
        title="Newsletter"
        description="A draft of last month's events and highlights is created on the 1st. Edit the markdown, then submit it to post to Discord. Owner only."
      />
      {hasOwnerAccess(user?.appRole) ? (
        <Newsletters />
      ) : (
        <p className="text-muted text-sm">Only the Owner can manage the newsletter.</p>
      )}
    </>
  )
}
