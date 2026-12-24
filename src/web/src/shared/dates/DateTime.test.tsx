import { render, screen } from '@testing-library/react'
import { describe, expect, it } from 'vitest'
import { createDateFormats, DateFormats, type DateSettings } from './dateFormats'
import { DateTime } from './DateTime'

const value = '2026-12-09T15:05:00Z'
const show = (settings: DateSettings) => {
  render(<DateFormats value={createDateFormats(settings)}><DateTime value={value} /></DateFormats>)
  return screen.getByRole('time')
}
const short = (locale?: string, timeZone?: string) => new Intl.DateTimeFormat(locale, { day: '2-digit', hour: '2-digit', minute: '2-digit', month: '2-digit', timeZone, year: 'numeric' }).format(new Date(value))

describe('DateTime', () => {
  it('uses the time zone and locale of the user, and says the time zone in the tooltip', () => {
    const time = show({ locale: 'nl-NL', timeZone: 'Asia/Kolkata' })
    expect(time).toHaveTextContent('09-12-2026, 20:35')
    expect(time).toHaveAttribute('title', 'woensdag 9 december 2026 om 20:35:00 Indiase tijd')
    expect(time).toHaveAttribute('datetime', value)
  })

  it.each([
    ['en-US', '01/05/2026, 09:05 AM', '12/28/2026, 11:45 PM'],
    ['en-GB', '05/01/2026, 09:05', '28/12/2026, 23:45'],
    ['sv-SE', '2026-01-05 09:05', '2026-12-28 23:45'],
  ])('has two digits for every part in %s, in the order of the locale', (locale, ...expected) => {
    const { short } = createDateFormats({ locale, timeZone: 'UTC' })
    expect(['2026-01-05T09:05:00Z', '2026-12-28T23:45:00Z'].map((x) => short.format(new Date(x)))).toEqual(expected)
  })

  it.each<[string, DateSettings, string]>([
    ['nothing', {}, short()],
    ['null', { locale: null, timeZone: null }, short()],
    ['an unknown time zone', { locale: 'nl-NL', timeZone: 'Secret/Zone' }, short('nl-NL')],
    ['an invalid locale', { locale: 'en-a', timeZone: 'Asia/Kolkata' }, short(undefined, 'Asia/Kolkata')],
  ])('falls back to the browser for %s, and only for that', (_, settings, expected) => {
    expect(show(settings)).toHaveTextContent(expected)
  })
})
