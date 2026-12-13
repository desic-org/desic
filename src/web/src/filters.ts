import type { ListPath, ListQuery } from './api'

// a filter of a list: the api's parameter (property), which is also its name in the address, e.g. ?nameContains=ada
// text: whatever the api does with a text, e.g. contains it
export interface Filter {
  kind: 'text'
  label: string
  property: string
}

// the filters that the api has for a list; another name, or the wrong kind for its type, doesn't compile
type FilterName<P extends ListPath> = Exclude<keyof ListQuery<P> & string, 'Asc' | 'Count' | 'IncludeTotalCount' | 'OrderBy' | 'StartIndex'>
export type FilterOf<P extends ListPath> = {
  [K in FilterName<P>]-?: NonNullable<ListQuery<P>[K]> extends string ? { kind: 'text'; label: string; property: K } : never
}[FilterName<P>]

// by property; undefined when the list isn't filtered by it
export type FilterValues = Record<string, string | undefined>

export function activeFilters(filters: readonly Filter[], values: FilterValues): Filter[] {
  return filters.filter((filter) => values[filter.property] !== undefined)
}

// the name in the address
export const parameterOf = ({ property }: Filter) => property[0].toLowerCase() + property.slice(1)

// a value from the address or a form; undefined when it is empty
export function parse(text: string | null): string | undefined {
  return text?.trim() || undefined
}

// the text of its badge
export function describe(filter: Filter, value: string): string {
  return `${filter.label}: ${value}`
}
