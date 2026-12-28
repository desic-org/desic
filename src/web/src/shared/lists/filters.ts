import type { ListPath, ListQuery } from '../../api'
import type { DateFormatters } from '../dates/dateFormats'
import { isDayOrTime, toMoment } from '../dates/moments'
import type { ItemSearch } from '../forms/useChoiceSearch'

// a filter of a list: the api's parameter (property), which is also its name in the address, e.g. ?nameContains=ada
// choice: one of a few values of the api, with their texts, or not filtered (offText); dateTime: a day, with or without a time, in the time zone of the user; item: one item of another list, by its id, chosen by typing a part of its name (search); number: a whole number; text: whatever the api does with a text, e.g. contains it; yesNo: yes, no, or not filtered
export type Filter = { label: string; property: string } & ({ kind: 'dateTime' | 'number' | 'text' | 'yesNo' } | Choice<string> | Item)
export type ItemFilter = Extract<Filter, Item>

interface Choice<Value extends string> {
  kind: 'choice'
  choices: readonly (readonly [value: Value, text: string])[]
  offText: string
}

interface Item {
  kind: 'item'
  search: ItemSearch
}

// the filters that the api has for a list; another name, or the wrong kind for its type, doesn't compile
type FilterName<P extends ListPath> = Exclude<keyof ListQuery<P> & string, 'Asc' | 'Count' | 'IncludeTotalCount' | 'OrderBy' | 'StartIndex'>
export type FilterOf<P extends ListPath> = {
  [K in FilterName<P>]-?: { label: string; property: K } & KindOf<K, NonNullable<ListQuery<P>[K]>>
}[FilterName<P>]
// the types of the api don't tell a date from a text, but its name does: every date with a time ends with On, and the two ends of a range with Min and Max
// a parameter with ids also has a name for it, e.g. RoleId, but nothing says of what: the search has to be the one of that list; the id of the items themselves isn't something to choose
type KindOf<K, T> = [T] extends [boolean]
  ? { kind: 'yesNo' }
  : [T] extends [number]
    ? { kind: 'number' }
    : [T] extends [string]
      ? string extends T
        ? { kind: K extends `${string}On${'Max' | 'Min'}` ? 'dateTime' : 'text' }
        : Choice<T>
      : [T] extends [string[]]
        ? K extends 'Id'
          ? never
          : K extends `${string}Id`
            ? Item
            : never
        : never

// the filters that lists share: a list adds those of the dates that it shows by default, [...ownFilters, ...createdFilters, ...modifiedFilters]
export const createdFilters = [
  { kind: 'dateTime', label: 'Created from', property: 'CreatedOnMin' },
  { kind: 'dateTime', label: 'Created until', property: 'CreatedOnMax' },
] as const
export const modifiedFilters = [
  { kind: 'dateTime', label: 'Modified from', property: 'ModifiedOnMin' },
  { kind: 'dateTime', label: 'Modified until', property: 'ModifiedOnMax' },
] as const

// for the user who may see deleted items, in a list whose api has them; ListPage adds them itself (canReadDeleted)
export const deletedFilters = [
  { kind: 'choice', label: 'Deleted', property: 'Deleted', offText: 'Excluded', choices: [['Include', 'Included'], ['Only', 'Only']] },
  { kind: 'dateTime', label: 'Deleted from', property: 'DeletedOnMin' },
  { kind: 'dateTime', label: 'Deleted until', property: 'DeletedOnMax' },
] as const satisfies FilterOf<'/v1/people'>[]

// whether the list asks for deleted items
export const includesDeleted = (values: FilterValues) => values.Deleted !== undefined

// the api refuses the dates of deleted items without the filter "Deleted": a date turns it on (Only, since the others have no such date), and turning it off removes the dates
// previous: the values before a change; an address has none
export function syncDeleted(values: FilterValues, previous: FilterValues = {}): FilterValues {
  if (includesDeleted(values) || (values.DeletedOnMin === undefined && values.DeletedOnMax === undefined)) return values
  return includesDeleted(previous) ? { ...values, DeletedOnMax: undefined, DeletedOnMin: undefined } : { ...values, Deleted: 'Only' }
}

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
export function parse(filter: Filter, text: string | null): FilterValue | undefined {
  const { kind } = filter
  if (kind === 'choice') return filter.choices.find(([value]) => value === text)?.[0]
  if (kind === 'item') return text && /^[\da-f]{8}(-[\da-f]{4}){3}-[\da-f]{12}$/i.test(text) ? text.toLowerCase() : undefined
  if (kind === 'text') return text?.trim() || undefined
  if (kind === 'number') {
    const number = text?.trim() ? Number(text) : NaN // also e.g. 036 and 1e3, as the number field of the browser
    return Number.isInteger(number) && number >= 0 && number <= maxNumber ? number : undefined
  }
  if (kind === 'dateTime') return text && isDayOrTime(text) ? text : undefined
  return text === 'true' ? true : text === 'false' ? false : undefined
}

// what the api gets: a day or time of the user becomes a moment in UTC, the first one for Min and the last one for Max, so that both include what is shown with that day or time
export function toApiValues(filters: readonly Filter[], values: FilterValues, timeZone: string): FilterValues {
  return Object.fromEntries(
    filters.map(({ kind, property }) => {
      const value = values[property]
      return [property, kind === 'dateTime' && value !== undefined ? toMoment(String(value), timeZone, property.endsWith('Max') ? 'last' : 'first') : value]
    }),
  )
}

// the text of its badge; the one of an item first has to load its name, see useItemName
export function describe(filter: Exclude<Filter, ItemFilter>, value: FilterValue, { formatDayOrTime }: DateFormatters): string {
  const { kind, label } = filter
  if (kind === 'choice') return `${label}: ${filter.choices.find((x) => x[0] === value)?.[1]}`
  if (kind === 'dateTime') return `${label}: ${formatDayOrTime(String(value))}`
  return `${label}: ${value === true ? 'Yes' : value === false ? 'No' : value}`
}
