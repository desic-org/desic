import { createContext } from 'react'

export interface DateSettings {
  locale?: string | null
  timeZone?: string | null
}

// undefined, which stands for the browser's own, when there is no value or the browser doesn't know it: both values can come from elsewhere, e.g. the identity provider
function known(options: DateSettings, value?: string | null): string | undefined {
  try {
    new Intl.DateTimeFormat(options.locale ?? undefined, { timeZone: options.timeZone ?? undefined })
    return value ?? undefined
  } catch {
    return undefined
  }
}

// only digits, always as many, so that the dates of a column are below each other; the locale decides their order and whether to use AM/PM
const day = { day: '2-digit', month: '2-digit', year: 'numeric' } as const
const time = { hour: '2-digit', minute: '2-digit' } as const

// the units of a duration, from large to small, with how many milliseconds each one has
const units = [['day', 86_400_000], ['hour', 3_600_000], ['minute', 60_000], ['second', 1000]] as const

// how long something took, e.g. 2 hr 5 min: at most the two largest units, rounded down, so that it never says more than it was
function formatDuration(locale: string | undefined, milliseconds: number) {
  const format = (value: number, unit: string) => new Intl.NumberFormat(locale, { maximumFractionDigits: 1, style: 'unit', unit }).format(value)
  if (milliseconds < 1000) return format(Math.floor(milliseconds), 'millisecond')
  if (milliseconds < 60_000) return format(Math.floor(milliseconds / 100) / 10, 'second')
  const largest = units.findIndex(([, size]) => milliseconds >= size)
  const [[unit, size], [nextUnit, nextSize]] = [units[largest], units[largest + 1]]
  const rest = Math.floor((milliseconds % size) / nextSize)
  return [format(Math.floor(milliseconds / size), unit), ...(rest > 0 ? [format(rest, nextUnit)] : [])].join(' ')
}

// short: shown on the page; full: with the name of the month and the time zone
export function createDateFormats({ locale, timeZone }: DateSettings) {
  const knownLocale = known({ locale }, locale)
  const zone = { timeZone: known({ timeZone }, timeZone) }
  const short = new Intl.DateTimeFormat(knownLocale, { ...day, ...time, ...zone })
  const usedTimeZone = short.resolvedOptions().timeZone
  return {
    full: new Intl.DateTimeFormat(knownLocale, { dateStyle: 'full', timeStyle: 'full', ...zone }),
    // a day or time that someone chose (see moments.ts), as it is: it is already in their time zone
    formatDayOrTime: (text: string) =>
      new Intl.DateTimeFormat(knownLocale, { ...day, ...(text.includes('T') && time), timeZone: 'UTC' }).format(new Date(text.includes('T') ? `${text}Z` : text)),
    formatDuration: (milliseconds: number) => formatDuration(knownLocale, milliseconds),
    short,
    timeZone: known({ timeZone: usedTimeZone }, usedTimeZone) ?? 'UTC', // the one that is used; a browser that doesn't know the one of the computer uses UTC, under a name that it doesn't accept itself (Etc/Unknown)
  }
}

export type DateFormatters = ReturnType<typeof createDateFormats>

// how dates are shown; filled by App with the settings of the signed-in user
export const DateFormats = createContext(createDateFormats({}))
