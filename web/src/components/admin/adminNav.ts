import {
  CalendarDays,
  Activity,
  FileJson,
  ArrowUpDown,
  LayoutDashboard,
  History,
  Newspaper,
  TrendingUp,
  UserPlus,
  Users,
} from 'lucide-react'

export const adminNav = [
  { to: '/admin', label: 'Dashboard', icon: LayoutDashboard, end: true },
  { to: '/admin/members', label: 'Members', icon: Users, end: false },
  { to: '/admin/members/new', label: 'Add member', icon: UserPlus, end: true },
  { to: '/admin/events', label: 'Events', icon: CalendarDays, end: false },
  { to: '/admin/recent-changes', label: 'Recent changes', icon: History, end: false },
  { to: '/admin/rank-sync', label: 'Rank sync', icon: ArrowUpDown, end: false },
  { to: '/admin/ranks', label: 'Rank thresholds', icon: TrendingUp, end: false, ownerOnly: true },
  {
    to: '/admin/activity-points',
    label: 'Activity points',
    icon: Activity,
    end: false,
    ownerOnly: true,
  },
  { to: '/admin/newsletter', label: 'Newsletter', icon: Newspaper, end: false, ownerOnly: true },
  { to: '/admin/dink', label: 'Dink admin', icon: FileJson, end: false, ownerOnly: true },
] as const
