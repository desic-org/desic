import { describe, expect, it } from 'vitest'
import { isDayOrTime, toMoment } from './moments'

describe('isDayOrTime', () => {
  it.each(['2026-12-09', '2026-12-09T14:30', '2026-12-09T00:00', '2028-02-29', '1000-01-01', '2999-12-31'])('accepts %s', (text) => {
    expect(isDayOrTime(text)).toBe(true)
  })

  it.each([
    '', 'abc', '2026', '2026-12', '2026-12-9', '09/12/2026', '2026-02-31', '2026-02-29', '2026-13-01', '2026-00-10', '0026-12-09', '3000-01-01', '202612-12-09',
    '2026-12-09T', 'T14:30', '14:30', '2026-12-09T24:00', '2026-12-09T14:60', '2026-12-09T14', '2026-12-09 14:30', '2026-12-09T14:30:15', '2026-12-09T14:30Z', '2026-12-09T14:30+01:00', ' 2026-12-09',
  ])('refuses "%s"', (text) => {
    expect(isDayOrTime(text)).toBe(false)
  })
})

describe('toMoment', () => {
  it.each([
    ['UTC', '2025-12-09T14:30', '2025-12-09T14:30:00.000Z', '2025-12-09T14:30:59.9999999Z'],
    ['UTC', '2025-12-09', '2025-12-09T00:00:00.000Z', '2025-12-09T23:59:59.9999999Z'],
    ['Asia/Kolkata', '2025-12-09', '2025-12-08T18:30:00.000Z', '2025-12-09T18:29:59.9999999Z'], // half an hour
    ['Asia/Kathmandu', '2025-12-09T14:30', '2025-12-09T08:45:00.000Z', '2025-12-09T08:45:59.9999999Z'], // a quarter
    ['America/New_York', '2025-12-09', '2025-12-09T05:00:00.000Z', '2025-12-10T04:59:59.9999999Z'],
    ['America/New_York', '1000-01-01', '1000-01-01T04:56:02.000Z', '1000-01-02T04:56:01.9999999Z'], // the oldest day, with seconds
    // the clock goes back: a time that happens twice, the minutes around it, and a day of 25 hours
    ['Europe/Amsterdam', '2025-10-26T02:30', '2025-10-26T00:30:00.000Z', '2025-10-26T01:30:59.9999999Z'],
    ['Europe/Amsterdam', '2025-10-26T01:59', '2025-10-25T23:59:00.000Z', '2025-10-25T23:59:59.9999999Z'],
    ['Europe/Amsterdam', '2025-10-26T02:59', '2025-10-26T00:59:00.000Z', '2025-10-26T01:59:59.9999999Z'],
    ['Europe/Amsterdam', '2025-10-26T03:00', '2025-10-26T02:00:00.000Z', '2025-10-26T02:00:59.9999999Z'],
    ['Europe/Amsterdam', '2025-10-26', '2025-10-25T22:00:00.000Z', '2025-10-26T22:59:59.9999999Z'],
    // it goes forward: a time that is skipped, and a day of 23 hours
    ['Europe/Amsterdam', '2025-03-30T02:30', '2025-03-30T01:00:00.000Z', '2025-03-30T00:59:59.9999999Z'],
    ['Europe/Amsterdam', '2025-03-30', '2025-03-29T23:00:00.000Z', '2025-03-30T21:59:59.9999999Z'],
    ['Australia/Lord_Howe', '2025-10-05T02:15', '2025-10-04T15:30:00.000Z', '2025-10-04T15:29:59.9999999Z'], // by half an hour
    // at midnight: a day that starts at 01:00, and one whose last hour happens twice
    ['America/Santiago', '2025-09-07', '2025-09-07T04:00:00.000Z', '2025-09-08T02:59:59.9999999Z'],
    ['America/Santiago', '2025-04-05', '2025-04-05T03:00:00.000Z', '2025-04-06T03:59:59.9999999Z'],
    // a whole day that was skipped: nothing is found between the two
    ['Pacific/Apia', '2011-12-30', '2011-12-30T10:00:00.000Z', '2011-12-30T09:59:59.9999999Z'],
  ])('in %s, %s is from %s until %s', (timeZone, text, first, last) => {
    expect([toMoment(text, timeZone, 'first'), toMoment(text, timeZone, 'last')]).toEqual([first, last])
  })

  // the limits are what a date in a list shows: the first and the last moment have the day itself, the ones just outside another day
  it('covers exactly the moments that are shown with that day, in every time zone', () => {
    const timeZones = Intl.supportedValuesOf('timeZone')
    expect(timeZones.length).toBeGreaterThan(400)
    for (const timeZone of timeZones) {
      const format = new Intl.DateTimeFormat('en-CA', { day: '2-digit', month: '2-digit', timeZone, year: 'numeric' })
      for (const day of ['2025-03-30', '2025-07-01', '2025-10-26', '2025-12-31']) {
        const first = Date.parse(toMoment(day, timeZone, 'first'))
        const last = Date.parse(toMoment(day, timeZone, 'last').replace('9999Z', 'Z'))
        expect([format.format(first), format.format(last), format.format(first - 1) < day, format.format(last + 1) > day], `${timeZone} ${day}`).toEqual([day, day, true, true])
      }
    }
  })
})
