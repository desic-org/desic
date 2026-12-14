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
  return {
    full: new Intl.DateTimeFormat(knownLocale, { dateStyle: 'full', timeStyle: 'full', ...zone }),
    short: new Intl.DateTimeFormat(knownLocale, { dateStyle: 'medium', timeStyle: 'short', ...zone }),
  }
}

// how dates are shown; filled by App with the settings of the signed-in user
export const DateFormats = createContext(createDateFormats({}))
