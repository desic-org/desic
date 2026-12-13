import { getListUrl, type ListItem, type ListOrderingProperty, type ListPath } from '../api'
import type { FilterOf } from '../filters'
import { useApi } from '../useApi'
import { useListParameters, type Order } from '../useListParameters'
import { ErrorMessage } from './ErrorMessage'
import { ListLink } from './ListLink'
import { PageHeading } from './PageHeading'
import { Pages } from './Pages'
import { SearchForm } from './SearchForm'
import { SortBy } from './SortBy'
import { Table, type Column } from './Table'

// a whole list page: heading, optional "Add" and filters, the table with sorting, and the pages; the address keeps the filters, order and page
// maxOrderCount: how many columns it can be sorted by at once; each one decides the order of the items that have the same value in the columns before it
export function ListPage<P extends ListPath>({
  addPath,
  cards = false,
  columns,
  filters = [],
  heading,
  maxOrderCount = 1,
  name,
  pageSize = 10,
  path,
}: {
  addPath?: string
  cards?: boolean // for a list whose columns don't fit on a phone: a card per row, and "Sort by" instead of the headers, when the list has little room
  columns: readonly Column<ListItem<P>, ListOrderingProperty<P>>[]
  filters?: readonly NoInfer<FilterOf<P>>[] // only the path decides P
  heading: string
  maxOrderCount?: number
  name: string // of the items, e.g. countries
  pageSize?: number
  path: P // of the api
}) {
  const sortable = columns.flatMap(({ label, property }) => (property ? [{ label, property }] : []))
  const { change, filterValues, order, startIndex } = useListParameters(sortable, pageSize, maxOrderCount, filters)
  const { data, error, reload } = useApi(
    getListUrl(path, { Asc: order.map((x) => x.ascending), Count: pageSize, IncludeTotalCount: true, OrderBy: order.map((x) => x.property), StartIndex: startIndex, ...filterValues }),
  )

  // the clicked column becomes the first one, or changes direction if it already is; the columns clicked before it follow, most recent first
  function sortBy(property: ListOrderingProperty<P>) {
    const current: Order<ListOrderingProperty<P>> = order.find((x) => x.property === property) ?? { ascending: true, property }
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
      {filters.length > 0 && (
        <SearchForm
          filter={filters[0]}
          label={`Search ${name}`}
          search={filterValues[filters[0].property]}
          onSearch={(text) => change({ filterValues: { ...filterValues, [filters[0].property]: text } })}
        />
      )}
      {cards && <SortBy columns={sortable} order={order[0]} onSort={sortBy} />}
      {!data && !error && <p>Loading...</p>}
      {error && <ErrorMessage error={error} onRetry={reload} />}
      {data && <Table caption={`Sorted by ${orderDescription.join(', then ')}`} cards={cards} columns={columns} items={data.items} order={order} onSort={sortBy} />}
      <Pages data={data} name={name} onChange={(startIndex, options) => change({ startIndex }, options)} pageSize={pageSize} startIndex={startIndex} />
    </section>
  )
}
