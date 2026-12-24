import { describe, expect, it } from 'vitest'
import { canonicalLocale, canonicalTimeZone, getLocaleChoices, getTimeZoneChoices, localeName, searchChoices, timeZoneName, withSaved } from './choices'

const zones = getTimeZoneChoices([
  { name: 'Africa/Abidjan', countryAlpha2: 'ci', countryName: "Côte d'Ivoire" },
  { name: 'America/Indiana/Knox', countryAlpha2: 'us', countryName: 'United States of America', comments: 'Central - IN (Starke)' },
  { name: 'America/New_York', countryAlpha2: 'us', countryName: 'United States of America', comments: 'Eastern (most areas)' },
  { name: 'Asia/Kolkata', countryAlpha2: 'in', countryName: 'India' },
  { name: 'Indian/Reunion', countryAlpha2: 're', countryName: 'Réunion' },
  { name: 'UTC' },
])

describe('searchChoices', () => {
  it.each([
    ['india', ['Asia/Kolkata', 'Indian/Reunion', 'America/Indiana/Knox']], // the whole word first, then what starts with the text
    ['new york', ['America/New_York']],
    ['NEW_YORK', ['America/New_York']],
    ['eastern', ['America/New_York']],
    ['reunion', ['Indian/Reunion']],
    ["cote d'iv", ['Africa/Abidjan']], // without accents and punctuation
    ['ork', []], // not in the middle of a word
    ['states utc', []], // every word
    [',', []],
  ])('finds %s', (text, values) => {
    expect(searchChoices(zones, text).map((x) => x.value)).toEqual(values)
  })

  it('puts what starts with the text first, also when the others have the whole word', () => {
    expect(searchChoices(getLocaleChoices(['ca-FR', 'fr-FR']), 'fr').map((x) => x.value)).toEqual(['fr-FR', 'ca-FR']) // Catalan (France) has "fr" in its value
  })

  it.each(['read-access', 'read access', 'read-acc'])('puts what has the words in its own text before what only has them in its detail: %s', (text) => {
    const permissions = ['users.manage-access', 'users.read-access'].map((key) => ({ detail: key === 'users.read-access' ? 'See the roles of users' : 'Give roles to users. To see them, users.read-access is needed too', text: key, value: key }))
    expect(searchChoices(permissions, text).map((x) => x.value)).toEqual(['users.read-access', 'users.manage-access'])
  })
})

describe('withSaved', () => {
  it.each([
    ['in the list', 'Asia/Kolkata', 'Asia/Kolkata', 6],
    ['an old name', 'US/Eastern', 'America/New York', 6],
    ['not in the list', 'Etc/GMT+5', 'Etc/GMT+5', 7],
    ['unknown to the browser', 'Secret/My_Zone', 'Secret/My Zone', 7],
  ])('has an entry for a saved time zone that is %s', (_, saved, text, count) => {
    const choices = withSaved(zones, saved, canonicalTimeZone, timeZoneName)
    expect(choices).toHaveLength(count)
    expect(choices.filter((x) => x.value === saved)).toEqual([expect.objectContaining({ text })])
  })

  it.each([['de', 'German (Germany)', 2], ['zh-TW', 'Chinese (Traditional, Taiwan)', 2], ['no', 'Norwegian', 3], ['en-a', 'en-a', 3]])('has an entry for the saved locale %s', (saved, text, count) => {
    const choices = withSaved(getLocaleChoices(['de-DE', 'zh-Hant-TW']), saved, canonicalLocale, localeName)
    expect(choices).toHaveLength(count)
    expect(choices.filter((x) => x.value === saved)).toEqual([expect.objectContaining({ text })])
  })

  it('adds nothing without a saved value', () => {
    expect(withSaved(zones, null, canonicalTimeZone, timeZoneName)).toBe(zones)
  })
})

it('only offers locales that the browser has a name and a format for, ordered by name', () => {
  expect(getLocaleChoices(['de-AT', 'nl-NL', 'suz-Sunu-NP', 'ady-RU', 'en-a']).map((x) => x.text)).toEqual(['Dutch (Netherlands)', 'German (Austria)'])
})
