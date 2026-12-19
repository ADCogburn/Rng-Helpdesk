import type { EventCategory, EventPoints, EventView, SaveEventRequest } from '@/api/types'

export const categoryLabels: Record<EventCategory, string> = {
  XpRace: 'XP race',
  Skilling: 'Skilling',
  Bossing: 'Bossing',
}

/** Mirrors the server defaults (`EventPoints.Default`, `ClanEvent.DefaultMinimumGain`). */
export const defaultPoints: EventPoints = { participation: 10, third: 5, second: 10, first: 15 }
export const defaultMinimumGain = (c: EventCategory) => (c === 'Bossing' ? 10 : 100_000)

export interface EventDraft {
  name: string
  description: string
  category: EventCategory
  start: string
  end: string
  metrics: string
  target: string
  autoEnroll: boolean
  minimumGain: string
  points: Record<keyof EventPoints, string>
}

/** `datetime-local` value (browser local time) for an ISO instant. */
export const toLocalInput = (iso: string) => {
  const d = new Date(iso)
  const pad = (n: number) => String(n).padStart(2, '0')
  return `${d.getFullYear()}-${pad(d.getMonth() + 1)}-${pad(d.getDate())}T${pad(d.getHours())}:${pad(d.getMinutes())}`
}

export const emptyDraft = (): EventDraft => ({
  name: '',
  description: '',
  category: 'XpRace',
  start: '',
  end: '',
  metrics: '',
  target: '',
  autoEnroll: true,
  minimumGain: String(defaultMinimumGain('XpRace')),
  points: {
    participation: String(defaultPoints.participation),
    third: String(defaultPoints.third),
    second: String(defaultPoints.second),
    first: String(defaultPoints.first),
  },
})

export const draftFromEvent = (e: EventView): EventDraft => ({
  name: e.name,
  description: e.description,
  category: e.category,
  start: toLocalInput(e.startUtc),
  end: toLocalInput(e.endUtc),
  metrics: e.metrics.join(', '),
  target: e.targetAmount === null ? '' : String(e.targetAmount),
  autoEnroll: e.autoEnroll,
  minimumGain: String(e.minimumGain),
  points: {
    participation: String(e.points.participation),
    third: String(e.points.third),
    second: String(e.points.second),
    first: String(e.points.first),
  },
})

export const hasErrors = (e: DraftErrors) => Object.keys(e).length > 0

export const parseMetrics = (s: string) =>
  s
    .split(',')
    .map((m) => m.trim())
    .filter(Boolean)

const isWhole = (s: string) => /^\d+$/.test(s.trim())

export type DraftErrors = Partial<
  Record<'name' | 'start' | 'end' | 'metrics' | 'target' | 'minimumGain' | 'points', string>
>

export function validateDraft(d: EventDraft): DraftErrors {
  const errors: DraftErrors = {}
  if (!d.name.trim()) errors.name = 'Give the event a name.'
  if (!d.start) errors.start = 'Pick a start.'
  if (!d.end) errors.end = 'Pick an end.'
  else if (d.start && new Date(d.end) <= new Date(d.start))
    errors.end = 'The end must be after the start.'
  if (parseMetrics(d.metrics).length === 0) errors.metrics = 'Enter at least one skill or boss.'
  if (d.target.trim() && (!isWhole(d.target) || Number(d.target) <= 0))
    errors.target = 'The target must be a whole number above zero.'
  if (!isWhole(d.minimumGain)) errors.minimumGain = 'Enter a whole number, 0 or more.'
  if (!Object.values(d.points).every(isWhole))
    errors.points = 'Points must be whole numbers, 0 or more.'
  return errors
}

export const toRequest = (d: EventDraft): SaveEventRequest => ({
  name: d.name.trim(),
  description: d.description.trim(),
  category: d.category,
  startUtc: new Date(d.start).toISOString(),
  endUtc: new Date(d.end).toISOString(),
  metrics: parseMetrics(d.metrics),
  targetAmount: d.category === 'XpRace' && d.target.trim() ? Number(d.target) : null,
  autoEnroll: d.autoEnroll,
  minimumGain: Number(d.minimumGain),
  points: {
    participation: Number(d.points.participation),
    third: Number(d.points.third),
    second: Number(d.points.second),
    first: Number(d.points.first),
  },
})
