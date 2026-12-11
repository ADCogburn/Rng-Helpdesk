import { AtSign } from 'lucide-react'
import { useState, type FormEvent } from 'react'
import { errorMessage } from '@/api/errors'
import { useChangeSignInName, useSignInName } from '@/api/hooks/auth'
import { SIGN_IN_NAME_HINT, validateSignInName } from '@/auth/signInNameRules'
import { Button, Card, CardHeader, FormField, Input, Skeleton, useToast } from '@/components/ui'

/** The member's own sign-in name. Private: only they and staff can see it. */
export function SignInNameCard() {
  const toast = useToast()
  const current = useSignInName()
  const change = useChangeSignInName()
  const [editing, setEditing] = useState(false)
  const [name, setName] = useState('')
  const [password, setPassword] = useState('')
  const [errors, setErrors] = useState<{ name?: string; password?: string }>({})
  const [serverError, setServerError] = useState<string | null>(null)

  function close() {
    setEditing(false)
    setName('')
    setPassword('')
    setErrors({})
    setServerError(null)
  }

  async function onSubmit(event: FormEvent) {
    event.preventDefault()
    setServerError(null)
    const found = {
      name: validateSignInName(name),
      password: password ? undefined : 'Enter your current password.',
    }
    setErrors(found)
    if (found.name || found.password) return
    try {
      await change.mutateAsync({ currentPassword: password, newSignInName: name.trim() })
    } catch (error) {
      setServerError(errorMessage(error, 'Could not change your sign-in name.'))
      return
    }
    toast.success(`Your sign-in name is now ${name.trim()}.`)
    close()
  }

  return (
    <Card>
      <CardHeader
        title="Sign-in name"
        description="What you type to sign in. Only you and clan staff can see it."
      />
      {current.isPending ? (
        <Skeleton className="h-10" />
      ) : current.isError ? (
        <p className="text-muted text-sm">Couldn&apos;t load your sign-in name.</p>
      ) : (
        <div className="border-line bg-bg/40 flex items-center gap-3 rounded-lg border px-3 py-2.5">
          <AtSign aria-hidden className="text-primary size-4 shrink-0" />
          <span className="truncate font-medium" data-testid="sign-in-name">
            {current.data.signInName}
          </span>
        </div>
      )}
      {editing ? (
        <form onSubmit={onSubmit} noValidate className="mt-4 flex flex-col gap-4">
          {serverError && (
            <div
              role="alert"
              className="border-danger/40 bg-danger/10 text-danger rounded-lg border px-3 py-2 text-sm"
            >
              {serverError}
            </div>
          )}
          <FormField label="New sign-in name" required error={errors.name} hint={SIGN_IN_NAME_HINT}>
            {(control) => (
              <Input
                {...control}
                autoComplete="username"
                autoFocus
                value={name}
                onChange={(e) => setName(e.target.value)}
              />
            )}
          </FormField>
          <FormField label="Current password" required error={errors.password}>
            {(control) => (
              <Input
                {...control}
                type="password"
                autoComplete="current-password"
                value={password}
                onChange={(e) => setPassword(e.target.value)}
              />
            )}
          </FormField>
          <div className="flex flex-wrap gap-2">
            <Button type="submit" loading={change.isPending}>
              Save sign-in name
            </Button>
            <Button variant="ghost" onClick={close}>
              Cancel
            </Button>
          </div>
        </form>
      ) : (
        <Button
          variant="secondary"
          className="mt-4"
          disabled={!current.isSuccess}
          onClick={() => setEditing(true)}
        >
          Change sign-in name
        </Button>
      )}
    </Card>
  )
}
