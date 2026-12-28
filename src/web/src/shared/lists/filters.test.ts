import { describe as group, expect, it } from 'vitest'
import type { ListPath } from '../../api'
import { roleSearch } from '../../roles/roleSearch'
import { createDateFormats } from '../dates/dateFormats'
import { createdFilters, deletedFilters, describe, modifiedFilters, parameterOf, parse, syncDeleted, toApiValues, type Filter, type FilterOf, type FilterValues } from './filters'

group('filters', () => {
  it('are named in the address like the parameter of the api, with a small first letter', () => {
    expect(parameterOf({ kind: 'text', label: 'Name contains', property: 'NameContains' })).toBe('nameContains')
  })

  it('are described by their label and value', () => {
    expect(describe({ kind: 'text', label: 'Name contains', property: 'NameContains' }, 'ada', createDateFormats({}))).toBe('Name contains: ada')
    expect(describe({ kind: 'number', label: 'Number', property: 'IsoId' }, 0, createDateFormats({}))).toBe('Number: 0')
    expect(describe({ kind: 'yesNo', label: 'Has a user', property: 'HasUser' }, true, createDateFormats({}))).toBe('Has a user: Yes')
    expect(describe({ kind: 'yesNo', label: 'Has a user', property: 'HasUser' }, false, createDateFormats({}))).toBe('Has a user: No')
    expect(describe(deletedFilters[0], 'Include', createDateFormats({}))).toBe('Deleted: Included')
  })

  it.each([
    ['en-US', '2026-12-09', 'Created from: 12/09/2026'],
    ['en-US', '2026-12-09T14:30', 'Created from: 12/09/2026, 02:30 PM'],
    ['nl-NL', '2026-12-09T00:05', 'Created from: 09-12-2026, 00:05'],
  ])('describe a day or time in the format of the user (%s), without converting it', (locale, value, expected) => {
    expect(describe(createdFilters[0], value, createDateFormats({ locale, timeZone: 'Pacific/Kiritimati' }))).toBe(expected)
  })

  it('send a day or time as a moment in UTC, the first one for Min and the last one for Max, and other values as they are', () => {
    const filters: Filter[] = [{ kind: 'text', label: 'Name contains', property: 'NameContains' }, ...createdFilters, ...modifiedFilters]
    const values = { CreatedOnMax: '2026-12-09', CreatedOnMin: '2026-12-09', ModifiedOnMax: '2026-12-09T14:30', ModifiedOnMin: undefined, NameContains: '2026-12-09' }

    expect(toApiValues(filters, values, 'Asia/Kolkata')).toEqual({
      CreatedOnMax: '2026-12-09T18:29:59.9999999Z',
      CreatedOnMin: '2026-12-08T18:30:00.000Z',
      ModifiedOnMax: '2026-12-09T09:00:59.9999999Z',
      ModifiedOnMin: undefined,
      NameContains: '2026-12-09',
    })
  })

  it.each([
    ['019b0000-0000-7000-8000-00000000000a', '019b0000-0000-7000-8000-00000000000a'],
    ['019B0000-0000-7000-8000-00000000000A', '019b0000-0000-7000-8000-00000000000a'],
    ['Support', undefined],
    ['019b0000-0000-7000-8000-00000000000', undefined],
    ['019b0000-0000-7000-8000-00000000000a,019b0000-0000-7000-8000-00000000000b', undefined],
    ['', undefined],
    [null, undefined],
  ])('only accept the id of an item in an address: %s', (text, expected) => {
    expect(parse({ kind: 'item', label: 'Role', property: 'RoleId', search: roleSearch }, text)).toBe(expected)
  })

  const [min, max] = [{ DeletedOnMin: '2026-12-01' }, { DeletedOnMax: '2026-12-09' }]
  it.each<[string, FilterValues, FilterValues | undefined, FilterValues]>([
    ['nothing without a date of deleted items', { CreatedOnMin: '2026-12-01' }, undefined, { CreatedOnMin: '2026-12-01' }],
    ['"Deleted" on with "from" in an address', min, undefined, { Deleted: 'Only', ...min }],
    ['"Deleted" on with "until" in an address', max, undefined, { Deleted: 'Only', ...max }],
    ['"Deleted" on when a date is added', { NameContains: 'ada', ...min }, { NameContains: 'ada' }, { Deleted: 'Only', NameContains: 'ada', ...min }],
    ['nothing when a date is added to "Included"', { Deleted: 'Include', ...min }, { Deleted: 'Include' }, { Deleted: 'Include', ...min }],
    ['both dates off with "Deleted", and no other filter', { CreatedOnMin: '2026-12-01', ...min, ...max }, { CreatedOnMin: '2026-12-01', Deleted: 'Only', ...min, ...max }, { CreatedOnMin: '2026-12-01' }],
    ['nothing when the last date is removed', { Deleted: 'Only' }, { Deleted: 'Only', ...min }, { Deleted: 'Only' }],
  ])('turn %s', (_, values, previous, expected) => {
    expect(syncDeleted(values, previous)).toEqual(expected) // toEqual ignores the ones that are undefined
  })

  // only checked by npm run build, since vitest doesn't look at types: an expected error that isn't there is an error too
  it('only compile when the api has them for that list', () => {
    const countries: FilterOf<'/v1/iso3166-countries'>[] = [
      { kind: 'text', label: 'Name contains', property: 'NameContains' },
      { kind: 'number', label: 'Number', property: 'IsoId' },
    ]
    const people: FilterOf<'/v1/people'> = { kind: 'yesNo', label: 'Has a user', property: 'HasUser' }
    // @ts-expect-error the api has no such parameter, and would ignore it
    const unknown: FilterOf<'/v1/people'> = { kind: 'text', label: 'Nickname', property: 'Nickname' }
    // @ts-expect-error written as in the api types, also the capitals
    const otherCase: FilterOf<'/v1/people'> = { kind: 'text', label: 'Name contains', property: 'nameContains' }
    const codes: FilterOf<'/v1/iso3166-countries'>[] = [{ kind: 'text', label: 'Alpha-2', property: 'Alpha2' }]
    // @ts-expect-error the filters of another list
    const otherList: FilterOf<'/v1/people'>[] = codes
    // @ts-expect-error not a text
    const notAText: FilterOf<'/v1/people'> = { kind: 'text', label: 'Has a user', property: 'HasUser' }
    // @ts-expect-error not a number
    const notANumber: FilterOf<'/v1/iso3166-countries'> = { kind: 'number', label: 'Alpha-2', property: 'Alpha2' }
    // @ts-expect-error not yes or no
    const notYesNo: FilterOf<'/v1/iso3166-countries'> = { kind: 'yesNo', label: 'Number', property: 'IsoId' }
    const shared: FilterOf<'/v1/people'>[] = [...createdFilters, ...modifiedFilters, ...deletedFilters]
    // @ts-expect-error a date, which a text can't be
    const notADate: FilterOf<'/v1/people'> = { kind: 'text', label: 'Created from', property: 'CreatedOnMin' }
    // @ts-expect-error a text, although the type of the api is the same as for a date
    const noDate: FilterOf<'/v1/people'> = { kind: 'dateTime', label: 'Name contains', property: 'NameContains' }
    const choice: FilterOf<'/v1/people'> = { kind: 'choice', label: 'Deleted', property: 'Deleted', offText: 'Excluded', choices: [['Only', 'Only']] }
    // @ts-expect-error a few values, which a text can't be
    const notAChoice: FilterOf<'/v1/people'> = { kind: 'text', label: 'Deleted', property: 'Deleted' }
    // @ts-expect-error a value that the api doesn't have
    const unknownChoice: FilterOf<'/v1/people'> = { kind: 'choice', label: 'Deleted', property: 'Deleted', offText: 'Excluded', choices: [['All', 'All']] }
    // @ts-expect-error a text, not a few values
    const noChoice: FilterOf<'/v1/people'> = { kind: 'choice', label: 'Name contains', property: 'NameContains', offText: 'Any', choices: [['ada', 'Ada']] }
    // @ts-expect-error the api has no deleted items for this list
    const noDeleted: FilterOf<'/v1/iso3166-countries'>[] = [...deletedFilters]
    const item: FilterOf<'/v1/users'> = { kind: 'item', label: 'Role', property: 'RoleId', search: roleSearch }
    // @ts-expect-error ids, which a text can't be
    const notAnItem: FilterOf<'/v1/users'> = { kind: 'text', label: 'Role', property: 'RoleId' }
    // @ts-expect-error a name, not ids
    const noItem: FilterOf<'/v1/users'> = { kind: 'item', label: 'Role', property: 'Role', search: roleSearch }
    // @ts-expect-error the ids of the items themselves
    const ownId: FilterOf<'/v1/people'> = { kind: 'item', label: 'Id', property: 'Id', search: roleSearch }
    // @ts-expect-error several values, but not ids
    const severalKeys: FilterOf<'/v1/people'> = { kind: 'item', label: 'Created by', property: 'CreatedByTypeKey', search: roleSearch }
    // @ts-expect-error a parameter of the page, which the list sets itself
    const startIndex: FilterOf<'/v1/people'>['property'] = 'StartIndex'
    // @ts-expect-error not a list
    const notAList: ListPath = '/v1/me'
    // @ts-expect-error its items have no id
    const withoutId: ListPath = '/v1/iana-time-zones'

    expect([countries, people, unknown, otherCase, otherList, notAText, notANumber, notYesNo, shared, notADate, noDate, choice, notAChoice, unknownChoice, noChoice, noDeleted, item, notAnItem, noItem, ownId, severalKeys, startIndex, notAList, withoutId]).toHaveLength(24)
  })
})
