// a day, with or without a time, as someone enters it and as it is kept in the address: 2026-12-09 or 2026-12-09T14:30
const notation = /^[12]\d{3}-\d\d-\d\d(T\d\d:\d\d)?$/ // the years 1000 to 2999, as in DateTimeField
const day = 24 * 60 * 60_000

// also checks that the day exists: the browser reads February 31 as March 3
export function isDayOrTime(text: string): boolean {
  if (!notation.test(text)) return false
  const date = new Date(text.includes('T') ? `${text}Z` : text)
  return !isNaN(date.getTime()) && date.toISOString().startsWith(text)
}

// the first or the last moment (in UTC, as the api expects it) at which a clock in the time zone shows this day or time
// a day is the whole day, and a time the whole minute, because that is how dates are shown; the api keeps seven decimals
// when the clock goes back, a time happens twice: the first one starts and the second one ends
// when it goes forward, a time is skipped: the first moment is the change itself and the last one just before it, so that nothing is found between them
export function toMoment(text: string, timeZone: string, bound: 'first' | 'last'): string {
  const format = new Intl.DateTimeFormat('en-US', { day: 'numeric', hour: 'numeric', hourCycle: 'h23', minute: 'numeric', month: 'numeric', second: 'numeric', timeZone, year: 'numeric' })
  // what the clock shows at a moment, as a number that can be compared
  const clock = (moment: number) => {
    const parts = Object.fromEntries(format.formatToParts(moment).map(({ type, value }) => [type, Number(value)]))
    return Date.UTC(parts.year, parts.month - 1, parts.day, parts.hour, parts.minute, parts.second)
  }

  const minute = text.includes('T') ? text : `${text}T${bound === 'first' ? '00:00' : '23:59'}`
  const time = Date.parse(`${minute}Z`)
  // with the difference to UTC of a day earlier and a day later: they are only different around a change of the clock
  const moments = [time - day, time + day].map((moment) => time - (clock(moment) - moment)).sort((a, b) => a - b)
  const shown = moments.filter((moment) => clock(moment) === time)
  if (shown.length > 0) return bound === 'first' ? new Date(shown[0]).toISOString() : toLastMoment(shown[shown.length - 1] + 60_000)

  // skipped: the change is between the two
  let [before, after] = moments
  while (after - before > 1) {
    const middle = Math.floor((before + after) / 2)
    if (clock(middle) < time) before = middle
    else after = middle
  }
  return bound === 'first' ? new Date(after).toISOString() : toLastMoment(after)
}

// just before the moment, with the seven decimals of the api
const toLastMoment = (moment: number) => new Date(moment - 1).toISOString().replace('Z', '9999Z')
