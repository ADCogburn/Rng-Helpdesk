import { useState, type FormEvent } from 'react'
import { errorMessage } from '@/api/errors'
import { useChangeMemberSignInName, useMemberSignInName } from '@/api/hooks/admin'
import type { AppRole, GetUserResponse } from '@/api/types'
import {
  canChangeSignInNameOf,
  SIGN_IN_NAME_HINT,
  validateSignInName,
} from '@/auth/signInNameRules'
import { Button, Card, CardHeader, FormField, Input, Skeleton, useToast } from '@/components/ui'
import { formatDateTime } from '@/lib/format'

/**
 * A member's sign-in name and its history, for staff. Staff can change it for members
 * ranked below them; the member's password is left alone.
 */
export function SignInNameCard({
  user,
  viewerRole,
}: {
  user: GetUserResponse
  viewerRole?: AppRole
}) {
  const toast = useToast()
  const q = useMemberSignInName(user.id)
  const change = useChangeMemberSignInName(user.id)
  const [name, setName] = useState('')
  const [error, setError] = useState<string>()
  const canChange = canChangeSignInNameOf(viewerRole, user.appRole)

  function onSubmit(event: FormEvent) {
    event.preventDefault()
    const found = validateSignInName(name)
    setError(found)
    if (found) return
    const next = name.trim()
    change.mutate(next, {
      onSuccess: () => {
        toast.success(`Sign-in name changed to ${next}.`)
        setName('')
      },
      onError: (e) => setError(errorMessage(e)),
    })
  }

  return (
    <Card>
      <CardHeader
        title="Sign-in name"
        description="What this member types to sign in. Never shown publicly."
      />
      {q.isPending ? (
        <Skeleton className="h-10" />
      ) : q.isError ? (
        <p className="text-muted text-sm">
          {errorMessage(q.error, "Couldn't load the sign-in name.")}
        </p>
      ) : (
        <>
          <p className="font-medium" data-testid="member-sign-in-name">
            {q.data.signInName}
          </p>
          {canChange ? (
            <form noValidate onSubmit={onSubmit} className="mt-4 flex flex-col gap-3">
              <FormField label="New sign-in name" error={error} hint={SIGN_IN_NAME_HINT}>
                {(c) => <Input {...c} value={name} onChange={(e) => setName(e.target.value)} />}
              </FormField>
              <div>
                <Button type="submit" variant="secondary" loading={change.isPending}>
                  Change sign-in name
                </Button>
              </div>
              <p className="text-muted text-xs">
                Their password stays the same. Let them know the new sign-in name.
              </p>
            </form>
          ) : (
            <p className="text-muted mt-3 text-sm">
              You can only change the sign-in name of members ranked below you.
            </p>
          )}
          {q.data.history.length > 0 && (
            <div className="mt-5">
              <h4 className="text-muted mb-2 text-xs font-semibold tracking-wide uppercase">
                History
              </h4>
              <ul className="flex flex-col gap-2 text-sm">
                {q.data.history.map((h) => (
                  <li key={`${h.changedAt}-${h.oldSignInName}`}>
                    <span className="font-medium">{h.oldSignInName}</span> &rarr;{' '}
                    <span className="font-medium">{h.newSignInName}</span>
                    <span className="text-muted">
                      {' '}
                      by{' '}
                      {h.changedByUserId === user.id
                        ? 'the member'
                        : (h.changedByName ?? 'unknown')}{' '}
                      · {formatDateTime(h.changedAt)}
                    </span>
                  </li>
                ))}
              </ul>
            </div>
          )}
        </>
      )}
    </Card>
  )
}
