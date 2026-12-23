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

// short: shown on the page; full: with the time zone
export function createDateFormats({ locale, timeZone }: DateSettings) {
  const knownLocale = known({ locale }, locale)
  const zone = { timeZone: known({ timeZone }, timeZone) }
  const short = new Intl.DateTimeFormat(knownLocale, { dateStyle: 'medium', timeStyle: 'short', ...zone })
  const usedTimeZone = short.resolvedOptions().timeZone
  return {
    full: new Intl.DateTimeFormat(knownLocale, { dateStyle: 'full', timeStyle: 'full', ...zone }),
    // a day or time that someone chose (see moments.ts), as it is: it is already in their time zone
    formatDayOrTime: (text: string) =>
      new Intl.DateTimeFormat(knownLocale, { dateStyle: 'medium', timeStyle: text.includes('T') ? 'short' : undefined, timeZone: 'UTC' }).format(new Date(text.includes('T') ? `${text}Z` : text)),
    short,
    timeZone: known({ timeZone: usedTimeZone }, usedTimeZone) ?? 'UTC', // the one that is used; a browser that doesn't know the one of the computer uses UTC, under a name that it doesn't accept itself (Etc/Unknown)
  }
}

export type DateFormatters = ReturnType<typeof createDateFormats>

// how dates are shown; filled by App with the settings of the signed-in user
export const DateFormats = createContext(createDateFormats({}))
