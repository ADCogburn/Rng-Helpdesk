import type { EventCategory, EventStatus } from '@/api/types'

export const categoryLabel: Record<EventCategory, string> = {
  XpRace: 'XP race',
  Skilling: 'Skilling',
  Bossing: 'Bossing',
}

/** What a gain counts: kills for bossing, XP otherwise. */
export const gainUnit = (category: EventCategory) => (category === 'Bossing' ? 'kc' : 'xp')

export const statusLabel: Record<EventStatus, string> = {
  Upcoming: 'Upcoming',
  Live: 'Live',
  Finalizing: 'Finalizing results',
  Completed: 'Completed',
  Cancelled: 'Cancelled',
}

/** "wise_old_man" style metric ids shown as "Wise old man". */
export const metricLabel = (metric: string) => {
  const text = metric.replace(/_/g, ' ')
  return text.charAt(0).toUpperCase() + text.slice(1)
}
