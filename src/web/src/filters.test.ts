import { describe as group, expect, it } from 'vitest'
import type { ListPath } from './api'
import { describe, parameterOf, type FilterOf } from './filters'

group('filters', () => {
  it('are named in the address like the parameter of the api, with a small first letter', () => {
    expect(parameterOf({ kind: 'text', label: 'Name contains', property: 'NameContains' })).toBe('nameContains')
  })

  it('are described by their label and value', () => {
    expect(describe({ kind: 'text', label: 'Name contains', property: 'NameContains' }, 'ada')).toBe('Name contains: ada')
    expect(describe({ kind: 'number', label: 'Number', property: 'IsoId' }, 0)).toBe('Number: 0')
    expect(describe({ kind: 'yesNo', label: 'Has a user', property: 'HasUser' }, true)).toBe('Has a user: Yes')
    expect(describe({ kind: 'yesNo', label: 'Has a user', property: 'HasUser' }, false)).toBe('Has a user: No')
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
    // @ts-expect-error a parameter of the page, which the list sets itself
    const startIndex: FilterOf<'/v1/people'>['property'] = 'StartIndex'
    // @ts-expect-error not a list
    const notAList: ListPath = '/v1/me'
    // @ts-expect-error its items have no id
    const withoutId: ListPath = '/v1/entity-types'

    expect([countries, people, unknown, otherCase, otherList, notAText, notANumber, notYesNo, startIndex, notAList, withoutId]).toHaveLength(11)
  })
})
