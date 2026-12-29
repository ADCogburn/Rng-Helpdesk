import { useState, type FormEvent } from 'react'
import { errorMessage } from '@/api/errors'
import { useSaveEvent } from '@/api/hooks/events'
import type { EventCategory, EventPoints, EventStatus } from '@/api/types'
import { Button, FormField, Input, MultiSelect, Select, Textarea } from '@/components/ui'
import { bosses, skills } from '@/lib/womMetrics'
import {
  categoryLabels,
  defaultMinimumGain,
  hasErrors,
  parseMetrics,
  toRequest,
  validateDraft,
  type EventDraft,
} from './eventForm'

export interface EventFormProps {
  /** Present when editing. */
  eventId?: number
  /** Status of the event being edited; a live event keeps its start, metrics, target and enrollment. */
  status?: EventStatus
  initial: EventDraft
  onSaved: () => void
}

const pointFields: [keyof EventPoints, string][] = [
  ['participation', 'Participation'],
  ['third', '3rd place bonus'],
  ['second', '2nd place bonus'],
  ['first', '1st place bonus'],
]

export function EventForm({ eventId, status, initial, onSaved }: EventFormProps) {
  const save = useSaveEvent(eventId)
  const [draft, setDraft] = useState(initial)
  const [submitted, setSubmitted] = useState(false)
  const errors = validateDraft(draft)
  const editing = eventId !== undefined
  const live = status === 'Live'

  const set = <K extends keyof EventDraft>(key: K, value: EventDraft[K]) =>
    setDraft((d) => ({ ...d, [key]: value }))

  const onCategory = (category: EventCategory) =>
    setDraft((d) => ({
      ...d,
      category,
      // Bosses and skills are different lists, so a new category starts the picks over.
      metrics: (category === 'Bossing') === (d.category === 'Bossing') ? d.metrics : '',
      // Keep the default in step with the category until staff type their own.
      minimumGain:
        d.minimumGain === String(defaultMinimumGain(d.category))
          ? String(defaultMinimumGain(category))
          : d.minimumGain,
    }))

  const onSubmit = (e: FormEvent) => {
    e.preventDefault()
    setSubmitted(true)
    if (hasErrors(errors)) return
    save.mutate(toRequest(draft), { onSuccess: onSaved })
  }

  return (
    <form onSubmit={onSubmit} noValidate className="space-y-6">
      {save.isError && (
        <div
          role="alert"
          className="border-danger/50 bg-danger/10 text-fg rounded-lg border p-3 text-sm"
        >
          {errorMessage(save.error, 'Could not save the event.')}
        </div>
      )}
      {live && (
        <p className="text-muted text-sm">
          This event is live, so its start, skills or bosses, target and enrollment can no longer
          change.
        </p>
      )}

      <FormField label="Name" required error={submitted ? errors.name : null}>
        {(c) => (
          <Input
            {...c}
            value={draft.name}
            maxLength={100}
            onChange={(e) => set('name', e.target.value)}
          />
        )}
      </FormField>
      <FormField label="Description">
        {(c) => (
          <Textarea
            {...c}
            value={draft.description}
            onChange={(e) => set('description', e.target.value)}
          />
        )}
      </FormField>

      <div className="grid gap-5 sm:grid-cols-2">
        <FormField
          label="Category"
          hint={editing ? 'The category cannot change after creating.' : undefined}
        >
          {(c) => (
            <Select
              {...c}
              value={draft.category}
              disabled={editing}
              onChange={(e) => onCategory(e.target.value as EventCategory)}
            >
              {Object.entries(categoryLabels).map(([value, label]) => (
                <option key={value} value={value}>
                  {label}
                </option>
              ))}
            </Select>
          )}
        </FormField>
        <FormField
          label={draft.category === 'Bossing' ? 'Bosses' : 'Skills'}
          required
          hint="Search and pick up to 10. They share one Wise Old Man competition, ranked by total gain."
          error={submitted ? errors.metrics : null}
        >
          {(c) => (
            <MultiSelect
              id={c.id}
              invalid={c.invalid}
              aria-describedby={c['aria-describedby']}
              options={draft.category === 'Bossing' ? bosses : skills}
              value={parseMetrics(draft.metrics)}
              disabled={live}
              placeholder={draft.category === 'Bossing' ? 'Search bosses…' : 'Search skills…'}
              onChange={(m) => set('metrics', m.join(', '))}
            />
          )}
        </FormField>
        <FormField
          label="Start"
          required
          hint="Your local time."
          error={submitted ? errors.start : null}
        >
          {(c) => (
            <Input
              {...c}
              type="datetime-local"
              value={draft.start}
              disabled={live}
              onChange={(e) => set('start', e.target.value)}
            />
          )}
        </FormField>
        <FormField
          label="End"
          required
          hint="Your local time."
          error={submitted ? errors.end : null}
        >
          {(c) => (
            <Input
              {...c}
              type="datetime-local"
              value={draft.end}
              onChange={(e) => set('end', e.target.value)}
            />
          )}
        </FormField>
        {draft.category === 'XpRace' && (
          <FormField
            label="Target XP"
            hint="Optional. First to reach it wins; the race still runs to the end."
            error={submitted ? errors.target : null}
          >
            {(c) => (
              <Input
                {...c}
                inputMode="numeric"
                value={draft.target}
                disabled={live}
                onChange={(e) => set('target', e.target.value)}
              />
            )}
          </FormField>
        )}
      </div>

      <label className="flex items-start gap-3 text-sm">
        <input
          type="checkbox"
          className="mt-0.5 size-4"
          checked={draft.autoEnroll}
          disabled={live}
          onChange={(e) => set('autoEnroll', e.target.checked)}
        />
        <span>
          <span className="font-medium">Enroll every active member automatically</span>
          <span className="text-muted block">When off, members join the event themselves.</span>
        </span>
      </label>

      <fieldset className="space-y-3">
        <legend className="text-fg mb-1 text-base font-semibold">Points</legend>
        <div className="grid gap-5 sm:grid-cols-3">
          <FormField
            label="Minimum gain"
            hint={
              draft.category === 'Bossing' ? 'Kills needed to qualify.' : 'XP needed to qualify.'
            }
            error={submitted ? errors.minimumGain : null}
          >
            {(c) => (
              <Input
                {...c}
                inputMode="numeric"
                value={draft.minimumGain}
                onChange={(e) => set('minimumGain', e.target.value)}
              />
            )}
          </FormField>
        </div>
        <div className="grid gap-5 sm:grid-cols-4">
          {pointFields.map(([key, label]) => (
            <FormField key={key} label={label}>
              {(c) => (
                <Input
                  {...c}
                  inputMode="numeric"
                  value={draft.points[key]}
                  onChange={(e) =>
                    setDraft((d) => ({ ...d, points: { ...d.points, [key]: e.target.value } }))
                  }
                />
              )}
            </FormField>
          ))}
        </div>
        {submitted && errors.points && (
          <p role="alert" className="text-danger text-sm">
            {errors.points}
          </p>
        )}
      </fieldset>

      <Button type="submit" loading={save.isPending}>
        {editing ? 'Save changes' : 'Create event'}
      </Button>
    </form>
  )
}
