import { describe, expect, it } from 'vitest'
import type { ListPath } from './api'
import { parameterOf, type FilterOf } from './filters'

describe('filters', () => {
  it('are named in the address like the parameter of the api, with a small first letter', () => {
    expect(parameterOf({ kind: 'text', label: 'Name contains', property: 'NameContains' })).toBe('nameContains')
  })

  // only checked by npm run build, since vitest doesn't look at types: an expected error that isn't there is an error too
  it('only compile when the api has them for that list', () => {
    const countries: FilterOf<'/v1/iso3166-countries'>[] = [{ kind: 'text', label: 'Name contains', property: 'NameContains' }]
    // @ts-expect-error the api has no such parameter, and would ignore it
    const unknown: FilterOf<'/v1/people'> = { kind: 'text', label: 'Nickname', property: 'Nickname' }
    // @ts-expect-error written as in the api types, also the capitals
    const otherCase: FilterOf<'/v1/people'> = { kind: 'text', label: 'Name contains', property: 'nameContains' }
    const codes: FilterOf<'/v1/iso3166-countries'>[] = [{ kind: 'text', label: 'Alpha-2', property: 'Alpha2' }]
    // @ts-expect-error the filters of another list
    const otherList: FilterOf<'/v1/people'>[] = codes
    // @ts-expect-error not a text
    const wrongKind: FilterOf<'/v1/people'> = { kind: 'text', label: 'Has a user', property: 'HasUser' }
    // @ts-expect-error a parameter of the page, which the list sets itself
    const startIndex: FilterOf<'/v1/people'>['property'] = 'StartIndex'
    // @ts-expect-error not a list
    const notAList: ListPath = '/v1/me'
    // @ts-expect-error its items have no id
    const withoutId: ListPath = '/v1/entity-types'

    expect([countries, unknown, otherCase, otherList, wrongKind, startIndex, notAList, withoutId]).toHaveLength(8)
  })
})
