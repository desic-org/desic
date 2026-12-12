import { useSearchParams } from 'react-router'

export interface Order<Property extends string> {
  ascending: boolean
  property: Property
}

interface ListParameters<Property extends string> {
  order: Order<Property>[]
  search: string
  startIndex: number
}

// the search text, order and page of a list, kept in the address so that they are still there after going back, reloading or sharing a link
// e.g. ?search=ada&sort=-CreatedOn,DisplayName&page=2 (- is descending); whatever is not valid, e.g. in an old link, is ignored
export function useListParameters<Property extends string>(columns: readonly { property: Property }[], pageSize: number, maxOrderCount = 1) {
  const [parameters, setParameters] = useSearchParams()

  const order: Order<Property>[] = []
  for (const item of (parameters.get('sort') ?? '').split(',')) {
    const ascending = !item.startsWith('-')
    const property = columns.find((column) => column.property === (ascending ? item : item.slice(1)))?.property
    if (property && order.length < maxOrderCount && !order.some((x) => x.property === property)) order.push({ ascending, property })
  }
  if (order.length === 0) order.push({ ascending: true, property: columns[0].property })

  const page = /^[1-9]\d{0,5}$/.test(parameters.get('page') ?? '') ? Number(parameters.get('page')) : 1
  const current: ListParameters<Property> = { order, search: parameters.get('search')?.trim() ?? '', startIndex: (page - 1) * pageSize }

  // only what is not the default
  function toQuery({ order, search, startIndex }: ListParameters<Property>) {
    const query = new URLSearchParams()
    if (search) query.set('search', search)
    const sort = order.map((x) => `${x.ascending ? '' : '-'}${x.property}`).join(',')
    if (sort !== columns[0].property) query.set('sort', sort)
    if (startIndex > 0) query.set('page', String(startIndex / pageSize + 1))
    return query.toString()
  }

  // the api searches and sorts the whole list, not only the items on this page, so another search text or order starts again at the first page
  // the values are compared, not the text of the address, which can have another order, invalid values or other parameters: those are only tidied up, without a new step
  function change(changes: Partial<ListParameters<Property>>, options?: { replace: boolean }) {
    const next = toQuery({ ...current, startIndex: 0, ...changes })
    const isSame = next === toQuery(current)
    if (next !== parameters.toString()) void setParameters(next, { replace: isSame || options?.replace })
  }

  return { ...current, change }
}
