import type { ListPath, ListQuery } from './api'

// a filter of a list: the api's parameter (property), which is also its name in the address, e.g. ?nameContains=ada
// number: a whole number; text: whatever the api does with a text, e.g. contains it; yesNo: yes, no, or not filtered
export interface Filter {
  kind: 'number' | 'text' | 'yesNo'
  label: string
  property: string
}

// the filters that the api has for a list; another name, or the wrong kind for its type, doesn't compile
type FilterName<P extends ListPath> = Exclude<keyof ListQuery<P> & string, 'Asc' | 'Count' | 'IncludeTotalCount' | 'OrderBy' | 'StartIndex'>
export type FilterOf<P extends ListPath> = {
  [K in FilterName<P>]-?: { kind: KindOf<NonNullable<ListQuery<P>[K]>>; label: string; property: K }
}[FilterName<P>]
type KindOf<T> = T extends boolean ? 'yesNo' : T extends number ? 'number' : T extends string ? 'text' : never

type FilterValue = boolean | number | string

// by property; undefined when the list isn't filtered by it
export type FilterValues = Record<string, FilterValue | undefined>

export function activeFilters(filters: readonly Filter[], values: FilterValues): Filter[] {
  return filters.filter((filter) => values[filter.property] !== undefined)
}

// the name in the address
export const parameterOf = ({ property }: Filter) => property[0].toLowerCase() + property.slice(1)

export const maxNumber = 999_999_999 // less than the largest one of the api (int)

// a value from the address or the panel; undefined when it is empty or invalid
export function parse({ kind }: Filter, text: string | null): FilterValue | undefined {
  if (kind === 'text') return text?.trim() || undefined
  if (kind === 'number') {
    const number = text?.trim() ? Number(text) : NaN // also e.g. 036 and 1e3, as the number field of the browser
    return Number.isInteger(number) && number >= 0 && number <= maxNumber ? number : undefined
  }
  return text === 'true' ? true : text === 'false' ? false : undefined
}

// the text of its badge
export function describe({ label }: Filter, value: FilterValue): string {
  return `${label}: ${value === true ? 'Yes' : value === false ? 'No' : value}`
}
