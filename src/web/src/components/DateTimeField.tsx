import { useId, useState } from 'react'
import { focusFilterButton } from './focusFilterButton'

interface Props {
  label: string // of the day
  name: string // of both in the form
  value: string // at the start: 2026-12-09 or 2026-12-09T14:30
}

// a day and, if someone wants, a time, with the fields of the browser, which don't let the form be submitted while they are incomplete or impossible
// not one field for both: that one can't be without a time, and Chromium then silently fills in the time of now
// the browser keeps what is typed, not React: that one would make an incomplete date empty, and Firefox then also removes the parts that were right
export function DateTimeField({ label, name, value }: Props) {
  const id = useId()
  const [day, time] = value.split('T')
  const [hasDay, setHasDay] = useState(day !== '')

  // the limits refuse a year of two digits, which is the year 26, and let Chromium go on after the fourth digit of a year; the same years as in moments.ts
  return (
    <div ref={focusFilterButton} className="date-time">
      <div className="field">
        <label id={`${id}-label`} htmlFor={`${id}-day`}>{label}</label>
        <input id={`${id}-day`} type="date" min="1000-01-01" max="2999-12-31" name={name} defaultValue={day} onChange={(event) => setHasDay(event.target.value !== '')} />
      </div>
      <div className="field">
        <label htmlFor={`${id}-time`}>Time (optional)</label>
        <input id={`${id}-time`} aria-describedby={`${id}-label`} type="time" name={name} defaultValue={time} disabled={!hasDay} />
      </div>
    </div>
  )
}
