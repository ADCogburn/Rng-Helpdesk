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

  // Avoid flashing "Sign in" while a stored session is still being checked.
  if (status === 'loading') return null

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
