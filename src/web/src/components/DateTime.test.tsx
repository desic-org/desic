import { render, screen } from '@testing-library/react'
import { describe, expect, it } from 'vitest'
import { createDateFormats, DateFormats, type DateSettings } from '../dateFormats'
import { DateTime } from './DateTime'

const value = '2026-12-09T15:05:00Z'
const show = (settings: DateSettings) => {
  render(<DateFormats value={createDateFormats(settings)}><DateTime value={value} /></DateFormats>)
  return screen.getByRole('time')
}
const short = (locale?: string, timeZone?: string) => new Intl.DateTimeFormat(locale, { dateStyle: 'medium', timeStyle: 'short', timeZone }).format(new Date(value))

describe('DateTime', () => {
  it('uses the time zone and locale of the user, and says the time zone in the tooltip', () => {
    const time = show({ locale: 'nl-NL', timeZone: 'Asia/Kolkata' })
    expect(time).toHaveTextContent('9 dec 2026, 20:35')
    expect(time).toHaveAttribute('title', 'woensdag 9 december 2026 om 20:35:00 Indiase tijd')
    expect(time).toHaveAttribute('datetime', value)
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
