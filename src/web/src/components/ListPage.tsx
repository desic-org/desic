import type { ApiUrl } from '../api'
import { useApi } from '../useApi'
import { useListParameters, type Order } from '../useListParameters'
import { ErrorMessage } from './ErrorMessage'
import { ListLink } from './ListLink'
import { PageHeading } from './PageHeading'
import { Pages } from './Pages'
import { SearchForm } from './SearchForm'
import { SortBy } from './SortBy'
import { Table, type Column } from './Table'

interface ListQuery<Property extends string> {
  Asc: boolean[]
  Count: number
  IncludeTotalCount: true
  OrderBy: Property[]
  StartIndex: number
}

// a whole list page: heading, optional "Add" and search, the table with sorting, and the pages; the address keeps the search, order and page
// maxOrderCount: how many columns it can be sorted by at once; each one decides the order of the items that have the same value in the columns before it
// search is undefined when nothing is searched, which makes the request leave it out and return everything
export function ListPage<Item extends { id: string }, Property extends string>({
  addPath,
  cards = false,
  columns,
  getUrl,
  heading,
  maxOrderCount = 1,
  name,
  pageSize = 10,
  searchLabel,
}: {
  addPath?: string
  cards?: boolean // for a list whose columns don't fit on a phone: a card per row, and "Sort by" instead of the headers, when the list has little room
  columns: readonly Column<Item, Property>[]
  getUrl: (query: ListQuery<Property>, search?: string) => ApiUrl<{ items: Item[]; startIndex: number; totalCount?: number | null }>
  heading: string
  maxOrderCount?: number
  name: string // of the items, e.g. countries
  pageSize?: number
  searchLabel?: string // no search form without it
}) {
  const sortable = columns.flatMap(({ label, property }) => (property ? [{ label, property }] : []))
  const { change, order, search, startIndex } = useListParameters(sortable, pageSize, maxOrderCount)
  const { data, error, reload } = useApi(
    getUrl({ Asc: order.map((x) => x.ascending), Count: pageSize, IncludeTotalCount: true, OrderBy: order.map((x) => x.property), StartIndex: startIndex }, search || undefined),
  )

  // the clicked column becomes the first one, or changes direction if it already is; the columns clicked before it follow, most recent first
  function sortBy(property: Property) {
    const current: Order<Property> = order.find((x) => x.property === property) ?? { ascending: true, property }
    const clicked = current === order[0] ? { ...current, ascending: !current.ascending } : current
    change({ order: [clicked, ...order.filter((x) => x !== current)].slice(0, maxOrderCount) })
  }

  const orderDescription = order.map((x) => `${sortable.find((column) => column.property === x.property)?.label} (${x.ascending ? 'ascending' : 'descending'})`)
  return (
    <section>
      <div className="page-header">
        <PageHeading>{heading}</PageHeading>
        {addPath && (
          <ListLink to={addPath} className="button primary" fromParent>
            Add
          </ListLink>
        )}
      </div>
      {searchLabel && <SearchForm label={searchLabel} search={search} onSearch={(search) => change({ search })} />}
      {cards && <SortBy columns={sortable} order={order[0]} onSort={sortBy} />}
      {!data && !error && <p>Loading...</p>}
      {error && <ErrorMessage error={error} onRetry={reload} />}
      {data && <Table caption={`Sorted by ${orderDescription.join(', then ')}`} cards={cards} columns={columns} items={data.items} order={order} onSort={sortBy} />}
      <Pages data={data} name={name} onChange={(startIndex, options) => change({ startIndex }, options)} pageSize={pageSize} startIndex={startIndex} />
    </section>
  )
}
