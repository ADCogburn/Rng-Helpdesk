import { useEffect, useRef, useState } from 'react'
import { BookOpen, CalendarDays, Menu, Shield, UserRound, X } from 'lucide-react'
import { Link } from 'react-router'
import { isAdminPlus, useAuth } from '@/auth'
import { hasOwnerAccess } from '@/auth/roles'
import { buttonClass } from '@/components/ui/buttonStyles'

const itemClass =
  'text-fg hover:bg-raised flex items-center gap-2 rounded-md px-3 py-2 text-sm font-medium transition'

/**
 * Right-hand nav for the public site: "Sign in" for visitors; a members menu (My profile,
 * Events, Guides, and Admin portal for staff) once signed in.
 */
export function AccountNavActions() {
  const { status, user } = useAuth()
  const [open, setOpen] = useState(false)
  const root = useRef<HTMLDivElement>(null)

  // Close on outside click and Escape (links close it themselves).
  useEffect(() => {
    if (!open) return
    const onClick = (e: MouseEvent) => {
      if (root.current && !root.current.contains(e.target as Node)) setOpen(false)
    }
    const onKey = (e: KeyboardEvent) => e.key === 'Escape' && setOpen(false)
    document.addEventListener('mousedown', onClick)
    document.addEventListener('keydown', onKey)
    return () => {
      document.removeEventListener('mousedown', onClick)
      document.removeEventListener('keydown', onKey)
    }
  }, [open])

  // While the session is still being checked, show an inert placeholder (not a "Sign in" link) the
  // size of the control it will become, so the header does not shift when the state resolves.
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
    <div ref={root} className="relative">
      <button
        type="button"
        aria-label="Members menu"
        aria-expanded={open}
        aria-haspopup="true"
        onClick={() => setOpen((o) => !o)}
        className={buttonClass('secondary', 'sm')}
      >
        {open ? <X aria-hidden className="size-4" /> : <Menu aria-hidden className="size-4" />}
        <span className="hidden sm:inline">Menu</span>
      </button>
      {open && (
        <ul
          onClick={() => setOpen(false)}
          className="border-line bg-surface absolute right-0 mt-2 w-52 rounded-lg border p-1 shadow-lg"
        >
          <li>
            <Link to="/me" className={itemClass}>
              <UserRound aria-hidden className="size-4" />
              My profile
            </Link>
          </li>
          <li>
            <Link to="/events" className={itemClass}>
              <CalendarDays aria-hidden className="size-4" />
              Events
            </Link>
          </li>
          {hasOwnerAccess(user.appRole) && (
            <li>
              <Link to="/guides" className={itemClass}>
                <BookOpen aria-hidden className="size-4" />
                Guides
              </Link>
            </li>
          )}
          {isAdminPlus(user.appRole) && (
            <li>
              <Link to="/admin" className={itemClass}>
                <Shield aria-hidden className="size-4" />
                Admin portal
              </Link>
            </li>
          )}
        </ul>
      )}
    </div>
  )
}
