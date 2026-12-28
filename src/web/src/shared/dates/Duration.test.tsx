import { render } from '@testing-library/react'
import { describe, expect, it } from 'vitest'
import { createDateFormats, DateFormats } from './dateFormats'
import { Duration } from './Duration'

const from = '2026-12-09T15:05:00Z'
const [second, minute, hour, day] = [1000, 60_000, 3_600_000, 86_400_000]
const show = (locale: string, from?: string | null, to?: string | null) =>
  render(<DateFormats value={createDateFormats({ locale })}><Duration from={from} to={to} /></DateFormats>).container.textContent
const showLength = (locale: string, milliseconds: number) => show(locale, from, new Date(Date.parse(from) + milliseconds).toISOString())

describe('Duration', () => {
  it.each([
    [0, '0 ms'],
    [850, '850 ms'],
    [999, '999 ms'],
    [second, '1 sec'],
    [12_345, '12.3 sec'],
    [minute - 1, '59.9 sec'], // always rounded down
    [minute, '1 min'],
    [65 * second, '1 min 5 sec'],
    [hour - 1, '59 min 59 sec'],
    [hour + 59 * second, '1 hr'], // only the unit right after the largest one
    [2 * hour + 5 * minute + 59 * second, '2 hr 5 min'],
    [day - 1, '23 hr 59 min'],
    [day, '1 day'],
    [3 * day + 4 * hour + 59 * minute, '3 days 4 hr'],
  ])('shows %i milliseconds as %s', (milliseconds, expected) => {
    expect(showLength('en-US', milliseconds)).toBe(expected)
  })

  it.each([
    [12_345, '12,3 sec'],
    [2 * hour + 5 * minute, '2 uur 5 min'],
    [3 * day + 4 * hour, '3 dagen 4 uur'],
  ])('shows %i milliseconds in the language of the user, as %s', (milliseconds, expected) => {
    expect(showLength('nl-NL', milliseconds)).toBe(expected)
  })

  it('shows nothing without a start or an end, or when the end is before the start', () => {
    expect([show('en-US', from, null), show('en-US', undefined, from), show('en-US', from, '2026-12-09T15:04:59Z')]).toEqual(['', '', ''])
  })

  it('knows dates with more digits than the browser uses, as the api returns them', () => {
    expect(show('en-US', '2026-12-09T15:05:00.1234567Z', '2026-12-09T15:05:01.3734567Z')).toBe('1.2 sec')
  })
})
