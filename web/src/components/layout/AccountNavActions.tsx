import { Shield, UserRound } from 'lucide-react'
import { Link, useLocation } from 'react-router'
import { isAdminPlus, useAuth } from '@/auth'
import { buttonClass } from '@/components/ui/buttonStyles'

/**
 * Right-hand nav buttons for the public site: "Sign in" for visitors; "My profile" (and "Admin"
 * for AdminPlus) once signed in. A link to the page already shown is left out.
 */
export function AccountNavActions() {
  const { status, user } = useAuth()
  const { pathname } = useLocation()

  // While the session is still being checked, show an inert placeholder (not a "Sign in" link) the
  // size of the buttons it will become, so the header does not shift when the state resolves.
  if (status === 'loading') {
    return (
      <div
        role="status"
        aria-label="Checking sign-in"
        className="bg-raised h-8 w-24 animate-pulse rounded-md"
      />
    )
  }

  if (status !== 'authenticated' || !user) {
    return (
      <Link to="/login" className={buttonClass('secondary', 'sm')}>
        Sign in
      </Link>
    )
  }

  return (
    <>
      {isAdminPlus(user.appRole) && (
        <Link to="/admin" className={buttonClass('primary', 'sm')}>
          <Shield aria-hidden className="size-4" />
          Admin
        </Link>
      )}
      {pathname !== '/me' && (
        <Link to="/me" aria-label="My profile" className={buttonClass('secondary', 'sm')}>
          <UserRound aria-hidden className="size-4" />
          <span className="hidden sm:inline">My profile</span>
        </Link>
      )}
    </>
  )
}
