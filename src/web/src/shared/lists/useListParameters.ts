import { useSearchParams } from 'react-router'
import { parameterOf, parse, syncDeleted, type Filter, type FilterValues } from './filters'

export interface Order<Property extends string> {
  ascending: boolean
  property: Property
}

// how many items a page of a list can have, the first one is the default; the api of every list has to allow the last one (MaximumAllowedCount), otherwise "Next" skips items
export const pageSizes = [10, 25, 50, 100] as const

const findPageSize = (value?: string | null) => pageSizes.find((x) => String(x) === value)

interface ListParameters<Property extends string> {
  filterValues: FilterValues
  order: Order<Property>[]
  pageSize: number
  startIndex: number
}

// the order as it is written in the address
const toSort = (order: readonly Order<string>[]) => order.map((x) => `${x.ascending ? '' : '-'}${x.property}`).join(',')

// the filters, order, page size and page of a list, kept in the address so that they are still there after going back, reloading or sharing a link
// e.g. ?nameContains=ada&hasUser=true&sort=-CreatedOn,DisplayName&pageSize=25&page=2 (- is descending); whatever is not valid, e.g. in an old link, is ignored
// defaultOrder: the order at the start, which the address leaves out; without it that is the first column, ascending
// savedPageSize: the one that the user chose for this list before, which is used when the address has no page size, but only for the first page:
// a page number says nothing without the size of a page, so then it is the default for everyone, and a link to a page shows everyone the same items
export function useListParameters<Property extends string>(
  columns: readonly { isShown?: (values: FilterValues) => boolean; property: Property }[],
  maxOrderCount = 1,
  filters: readonly Filter[] = [],
  savedPageSize?: number | null,
  defaultOrder: Order<Property> = { ascending: true, property: columns[0].property },
) {
  const [parameters, setParameters] = useSearchParams()
  const filterValues = syncDeleted(Object.fromEntries(filters.map((filter) => [filter.property, parse(filter, parameters.get(parameterOf(filter)))])))
  const isShown = (property: Property, values: FilterValues) => columns.find((x) => x.property === property)?.isShown?.(values) ?? true // a list without the column isn't sorted by it either

  const order: Order<Property>[] = []
  for (const item of (parameters.get('sort') ?? '').split(',')) {
    const ascending = !item.startsWith('-')
    const property = columns.find((column) => column.property === (ascending ? item : item.slice(1)))?.property
    if (property && isShown(property, filterValues) && order.length < maxOrderCount && !order.some((x) => x.property === property)) order.push({ ascending, property })
  }
  if (order.length === 0) order.push(defaultOrder)

  const page = /^[1-9]\d{0,5}$/.test(parameters.get('page') ?? '') ? Number(parameters.get('page')) : 1
  const ownPageSize = findPageSize(String(savedPageSize)) ?? pageSizes[0]
  const addressPageSize = findPageSize(parameters.get('pageSize')) ?? (page > 1 ? pageSizes[0] : undefined)
  const pageSize = addressPageSize ?? ownPageSize
  const current: ListParameters<Property> = { filterValues, order, pageSize, startIndex: (page - 1) * pageSize }

  // only what is not the default; on the first page the page size is always there without ownPageSize
  function toQuery({ filterValues, order, pageSize, startIndex }: ListParameters<Property>, ownPageSize?: number) {
    const query = new URLSearchParams()
    for (const filter of filters) {
      const value = filterValues[filter.property]
      if (value !== undefined) query.set(parameterOf(filter), String(value))
    }
    const sort = toSort(order.filter((x) => isShown(x.property, filterValues)))
    if (sort && sort !== toSort([defaultOrder])) query.set('sort', sort)
    if (pageSize !== (startIndex > 0 ? pageSizes[0] : ownPageSize)) query.set('pageSize', String(pageSize))
    if (startIndex > 0) query.set('page', String(startIndex / pageSize + 1))
    return query.toString()
  }

  // the api filters and sorts the whole list, not only the items on this page, so another filter or order starts again at the first page
  // the values are compared, not the text of the address, which can have another order, invalid values or other parameters: those are only tidied up, without a new step
  // savesPageSize: the page size is also saved, so an address without one then means the new one
  function change(changes: Partial<ListParameters<Property>>, { replace = false, savesPageSize = false } = {}) {
    const changed = { ...current, startIndex: 0, ...changes }
    changed.filterValues = syncDeleted(changed.filterValues, filterValues)
    const nextOwnPageSize = savesPageSize ? changed.pageSize : ownPageSize
    const next = toQuery(changed, nextOwnPageSize)
    const isSame = toQuery(changed) === toQuery({ ...current, pageSize: addressPageSize ?? nextOwnPageSize })
    if (next !== parameters.toString()) void setParameters(next, { replace: isSame || replace })
  }

  return { ...current, change }
}
