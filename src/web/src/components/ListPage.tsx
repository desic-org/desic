import { use } from 'react'
import { getListUrl, type ListItem, type ListOrderingProperty, type ListPath } from '../api'
import { DateFormats } from '../dateFormats'
import { activeFilters, toApiValues, type FilterOf } from '../filters'
import { useApi } from '../useApi'
import { useListParameters, type Order } from '../useListParameters'
import { ErrorMessage } from './ErrorMessage'
import { FilterBadges } from './FilterBadges'
import { FilterButton } from './FilterButton'
import { focusFilterButton } from './focusFilterButton'
import { ListLink } from './ListLink'
import { PageHeading } from './PageHeading'
import { Pages } from './Pages'
import { SortBy } from './SortBy'
import { Table, type Column } from './Table'

// a whole list page: heading, optional filters and "Add", the table with sorting, and the pages; the address keeps the filters, order and page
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
  const { timeZone } = use(DateFormats) // the one of the dates in the list
  const { data, error, isCurrent, reload } = useApi(
    getListUrl(path, { Asc: order.map((x) => x.ascending), Count: pageSize, IncludeTotalCount: true, OrderBy: order.map((x) => x.property), StartIndex: startIndex, ...toApiValues(filters, filterValues, timeZone) }),
  )

  // the clicked column becomes the first one, or changes direction if it already is; the columns clicked before it follow, most recent first
  function sortBy(property: ListOrderingProperty<P>) {
    const current: Order<ListOrderingProperty<P>> = order.find((x) => x.property === property) ?? { ascending: true, property }
    const clicked = current === order[0] ? { ...current, ascending: !current.ascending } : current
    change({ order: [clicked, ...order.filter((x) => x !== current)].slice(0, maxOrderCount) })
  }

  const isEmpty = data !== undefined && data.items.length === 0 && data.startIndex === 0
  const isFiltered = activeFilters(filters, filterValues).length > 0
  // while the answer for other filters is awaited, the previous data doesn't say why the list is empty
  const emptyText = !isCurrent ? undefined : isFiltered ? `No ${name} match your filters` : `No ${name} yet`

  const orderDescription = order.map((x) => `${sortable.find((column) => column.property === x.property)?.label} (${x.ascending ? 'ascending' : 'descending'})`)
  return (
    <section>
      <div className="page-header">
        <PageHeading>{heading}</PageHeading>
        <div className="header-actions">
          {filters.length > 0 && <FilterButton filters={filters} name={name} values={filterValues} onApply={(filterValues) => change({ filterValues })} />}
          {addPath && (
            <ListLink to={addPath} className="button primary" fromParent>
              Add
            </ListLink>
          )}
        </div>
      </div>
      <FilterBadges filters={filters} values={filterValues} onChange={(filterValues) => change({ filterValues })} />
      {cards && <SortBy columns={sortable} order={order[0]} onSort={sortBy} />}
      {((!data && !error) || (isEmpty && !isCurrent)) && <p>Loading...</p>}
      {error && <ErrorMessage error={error} onRetry={reload} />}
      {data && !isEmpty && (
        <div ref={focusFilterButton}>
          <Table caption={`Sorted by ${orderDescription.join(', then ')}`} cards={cards} columns={columns} items={data.items} order={order} onSort={sortBy} />
        </div>
      )}
      <Pages
        data={data}
        emptyText={emptyText}
        isEmpty={isEmpty}
        name={name}
        onChange={(startIndex, options) => change({ startIndex }, options)}
        pageSize={pageSize}
        startIndex={startIndex}
      />
      {isEmpty && isFiltered && (
        <button ref={focusFilterButton} onClick={() => change({ filterValues: {} })}>
          Clear filters
        </button>
      )}
    </section>
  )
}
