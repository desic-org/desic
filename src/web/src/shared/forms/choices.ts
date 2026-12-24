import type { components } from '../../api-types'

// an entry of a long list: what is saved, what is shown, and more to show and search in
export interface Choice {
  value: string
  text: string
  detail?: string
  otherNames?: string // only to search in
}

export type TimeZone = components['schemas']['ListIanaTimeZonesResult']['items'][number]

const languageNames = new Intl.DisplayNames('en', { fallback: 'none', languageDisplay: 'standard', type: 'language' })

// e.g. Dutch (Netherlands) for nl-NL; undefined when the browser has no name for it, or it isn't a locale
function findLocaleName(tag: string): string | undefined {
  try {
    return languageNames.of(tag)
  } catch {
    return undefined
  }
}

export const localeName = (tag: string) => findLocaleName(tag) ?? tag
export const timeZoneName = (name: string) => name.replaceAll('_', ' ')

// only the locales that the browser has a name and a date format for, the others would change nothing
export function getLocaleChoices(tags: readonly string[]): Choice[] {
  return tags
    .flatMap((tag) => {
      const text = findLocaleName(tag)
      return text && Intl.DateTimeFormat.supportedLocalesOf(tag).length > 0 ? [{ text, value: tag }] : []
    })
    .sort((a, b) => a.text.localeCompare(b.text, 'en'))
}

export function getTimeZoneChoices(timeZones: readonly TimeZone[]): Choice[] {
  return timeZones.map(({ comments, countryName, name }) => ({ detail: [countryName, comments].filter(Boolean).join(', ') || undefined, text: timeZoneName(name), value: name }))
}

// different names of the same locale or time zone give the same text, as far as the browser knows: "de" and "de-DE", or "Asia/Calcutta" and "Asia/Kolkata"
export const canonicalLocale = (tag: string) => new Intl.Locale(tag).maximize().toString()
export const canonicalTimeZone = (timeZone: string) => new Intl.DateTimeFormat('en', { timeZone }).resolvedOptions().timeZone

export const getBrowserTimeZone = () => new Intl.DateTimeFormat().resolvedOptions().timeZone

// the list with an entry for the saved value, which can be another name of one of the entries (from the browser at registration, or from the identity provider) or not be in the list at all
// the entry gets the saved value, so that saving the form without choosing something else doesn't change it
export function withSaved(choices: readonly Choice[], saved: string | null | undefined, canonical: (value: string) => string, name: (value: string) => string): readonly Choice[] {
  if (!saved || choices.some((x) => x.value === saved)) return choices
  const same = (value: string) => {
    try {
      return canonical(value) === canonical(saved)
    } catch {
      return false // a name that the browser doesn't know
    }
  }
  const match = choices.find((x) => same(x.value))
  return match ? choices.map((x) => (x === match ? { ...x, value: saved } : x)) : [{ text: name(saved), value: saved }, ...choices]
}

// lower case, without accents, and with spaces for punctuation
const normalize = (text: string) => text.normalize('NFD').replace(/\p{M}/gu, '').toLowerCase().replace(/[^\p{L}\p{N}]+/gu, ' ').trim()

// the choices in which every typed word starts a word; first those with the whole words, so that "india" finds India before Indiana,
// in both groups first those that start with the text, so that "nether" finds Netherlands before Caribbean Netherlands,
// and then those with the words in their own text, so that "read-access" finds users.read-access before another permission whose detail mentions it
export function searchChoices(choices: readonly Choice[], text: string): readonly Choice[] {
  const words = normalize(text).split(' ').filter(Boolean)
  if (words.length === 0) return [] // only punctuation
  const found = choices
    .map((choice) => ({ choice, text: ` ${normalize(`${choice.text} ${choice.detail ?? ''} ${choice.otherNames ?? ''} ${choice.value}`)} ` }))
    .filter(({ text }) => words.every((word) => text.includes(` ${word}`)))
  const hasInOwnText = (choice: Choice) => words.every((word) => ` ${normalize(choice.text)}`.includes(` ${word}`))
  const rank = ({ choice, text }: (typeof found)[number]) => (words.every((word) => text.includes(` ${word} `)) ? 0 : 4) + (text.startsWith(` ${words.join(' ')}`) ? 0 : 2) + (hasInOwnText(choice) ? 0 : 1)
  return found.sort((a, b) => rank(a) - rank(b)).map((x) => x.choice) // those with the same rank stay in their order
}
