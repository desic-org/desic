import { http, HttpResponse } from 'msw'
import type { CountryList, CurrentUser, Person, PersonList, User } from '../api'
import type { PageProps } from '../app/pages'

const createdOrModified = { by: { id: '1', name: 'System', type: { key: 'labl', name: 'Label' } }, on: '2026-01-01T00:00:00Z' }

// by whom and when an item was deleted
export const deleted = { by: { id: '7', name: 'bob', type: { key: 'user', name: 'User' } }, on: '2026-12-09T12:00:00Z' }

// by whom and when an item of a list was created and last modified
export function createdAndModified(createdOn: string, modifiedOn = createdOn) {
  return { created: { ...createdOrModified, on: createdOn }, modified: { ...createdOrModified, on: modifiedOn } }
}

export const userWithPermission: CurrentUser = {
  created: createdOrModified,
  id: '1',
  isActive: true,
  modified: createdOrModified,
  permissions: ['countries.read'],
  personId: '2',
  preferences: { lists: [] },
  username: 'ada.lovelace',
}

export const userItem: User = {
  created: createdOrModified,
  displayName: 'Ada Lovelace',
  id: '1',
  isActive: true,
  modified: createdOrModified,
  personId: '2',
  username: 'ada.lovelace',
}

// the part of a list of countries (named Country 1, Country 2, ...) that the request asks for
export function getCountries(request: Request, totalCount: number): CountryList {
  const query = new URL(request.url).searchParams
  const startIndex = Number(query.get('StartIndex'))
  const count = Math.min(Number(query.get('Count')), totalCount - startIndex)
  const items = Array.from({ length: count }, (_, index) => {
    const number = startIndex + index + 1
    return { ...createdAndModified('2026-01-01T10:00:00Z'), alpha2: 'aa', alpha3: 'aaa', id: String(number), isoId: number, name: `Country ${number}` }
  })
  return { items, startIndex, totalCount }
}

export const person: Person = {
  created: createdOrModified,
  displayName: 'Ada Lovelace',
  displayNameSource: 'IdentityProvider',
  familyName: 'Lovelace',
  familyNameSource: 'User',
  givenNameSource: 'User',
  id: '2',
  localeSource: 'User',
  modified: createdOrModified,
  timeZone: 'Europe/London',
  timeZoneSource: 'User',
}

export const personWithContactDetails: Person = {
  ...person,
  emailAddresses: [
    { address: 'ada@example.com', id: 'e1', isPrimary: true, isVerified: true, source: 'IdentityProvider' },
    { address: 'ada@home.example', id: 'e2', isPrimary: false, isVerified: false, source: 'User' },
  ],
  phoneNumbers: [],
}

// the part of a list of people (named Person 1, Person 2, ...) that the request asks for
export function getPeople(request: Request, totalCount: number): PersonList {
  const query = new URL(request.url).searchParams
  const startIndex = Number(query.get('StartIndex'))
  const count = Math.min(Number(query.get('Count')), totalCount - startIndex)
  const items = Array.from({ length: count }, (_, index) => {
    const number = startIndex + index + 1
    return { ...createdAndModified('2026-01-01T10:00:00Z', '2026-01-02T10:00:00Z'), displayName: `Person ${number}`, id: String(number) }
  })
  return { items, startIndex, totalCount }
}

// the properties of a page, for a user with the given permissions
export function pageProps(permissions: string[] = [], onPersonSaved: PageProps['onPersonSaved'] = () => {}): PageProps {
  return { hasMenu: true, onOwnAccessChanged: () => {}, onPersonSaved, user: { ...userWithPermission, permissions } }
}

// the lists of the form for a person
export const choiceLists = [
  http.get('/api/v1/cldr-locales', () => HttpResponse.json({ startIndex: 0, items: [{ tag: 'de-DE' }, { tag: 'en-GB' }, { tag: 'nl-NL' }] })),
  http.get('/api/v1/iana-time-zones', () => HttpResponse.json({ startIndex: 0, items: [{ countryAlpha2: 'in', countryName: 'India', name: 'Asia/Kolkata' }, { countryAlpha2: 'gb', countryName: 'United Kingdom', name: 'Europe/London' }] })),
]
