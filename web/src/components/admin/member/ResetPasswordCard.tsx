import { AlertTriangle, KeyRound } from 'lucide-react'
import { useState } from 'react'
import { errorMessage } from '@/api/errors'
import { useResetMemberPassword } from '@/api/hooks/admin'
import type { AppRole, GetUserResponse, ResetMemberPasswordResponse } from '@/api/types'
import { outranks } from '@/auth/roles'
import { Button, Card, CardHeader, ConfirmDialog } from '@/components/ui'
import { CredentialRow } from '../CredentialRow'

/**
 * Lets staff reset the password of a member ranked below them: the way back in for a member who
 * has forgotten it. The new temporary password is shown once; the member must change it at their
 * next sign-in. Their sign-in name is left alone.
 */
export function ResetPasswordCard({
  user,
  viewerRole,
}: {
  user: GetUserResponse
  viewerRole?: AppRole
}) {
  const reset = useResetMemberPassword(user.id)
  const [confirming, setConfirming] = useState(false)
  const [outcome, setOutcome] = useState<ResetMemberPasswordResponse>()
  const [error, setError] = useState<string>()
  const canReset = outranks(viewerRole, user.appRole)

  function onConfirm() {
    setError(undefined)
    reset.mutate(undefined, {
      onSuccess: (res) => setOutcome(res),
      onError: (e) => setError(errorMessage(e)),
      onSettled: () => setConfirming(false),
    })
  }

  return (
    <Card>
      <CardHeader title="Password" description="Reset it if this member can't sign in." />
      {!canReset ? (
        <p className="text-muted text-sm">
          You can only reset the password of members ranked below you.
        </p>
      ) : outcome?.directMessageSent ? (
        <p role="status" className="text-fg text-sm">
          The new temporary password was sent to the member on Discord. It isn&apos;t shown here.
          They must change it the next time they sign in.
        </p>
      ) : outcome?.temporaryPassword ? (
        <div className="flex flex-col gap-3">
          <dl>
            <CredentialRow label="Temporary password" value={outcome.temporaryPassword} />
          </dl>
          <div className="border-primary/40 bg-primary/10 text-fg flex items-start gap-3 rounded-lg border p-4 text-sm">
            <AlertTriangle aria-hidden className="text-primary mt-0.5 size-4 shrink-0" />
            <p>
              <strong>
                We couldn&apos;t DM the member, so pass this on yourself. It will not be shown
                again.
              </strong>{' '}
              The member must change it the next time they sign in. Their sign-in name is unchanged.
            </p>
          </div>
        </div>
      ) : (
        <div className="flex flex-col gap-3">
          <div>
            <Button
              variant="secondary"
              leftIcon={<KeyRound aria-hidden className="size-4" />}
              onClick={() => setConfirming(true)}
            >
              Reset password
            </Button>
          </div>
          {error && (
            <p role="alert" className="text-danger text-sm">
              {error}
            </p>
          )}
        </div>
      )}
      <ConfirmDialog
        open={confirming}
        tone="danger"
        title="Reset password?"
        description="Their current password will stop working. They'll be sent a temporary password on Discord (you'll see it only if the DM fails), which they must change when they next sign in."
        confirmLabel="Reset password"
        loading={reset.isPending}
        onCancel={() => setConfirming(false)}
        onConfirm={onConfirm}
      />
    </Card>
  )
}
