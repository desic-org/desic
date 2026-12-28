import { use } from 'react'
import { getListUrl, type ListItem, type ListOrderingProperty, type ListPath, type ListPreference, type ListQuery, type Person } from '../../api'
import { DateFormats } from '../dates/dateFormats'
import { DateTime } from '../dates/DateTime'
import { ErrorMessage } from '../ErrorMessage'
import { PageHeading } from '../PageHeading'
import { useListPreference } from '../preferences/preferences'
import { useApi } from '../useApi'
import { ColumnsButton } from './ColumnsButton'
import { FilterBadges } from './FilterBadges'
import { FilterButton } from './FilterButton'
import { activeFilters, deletedFilters, includesDeleted, toApiValues, type Filter, type FilterOf } from './filters'
import { focusFilterButton } from './focusFilterButton'
import { isColumnShown } from './isColumnShown'
import { ListLink } from './ListLink'
import { Pages } from './Pages'
import { SortBy } from './SortBy'
import { Table, type Column } from './Table'
import { pageSizes, useListParameters, type Order } from './useListParameters'

// states whether the user may see deleted items, for a list whose api can return them; forgetting it doesn't compile, nor does stating it for another list
// it also doesn't compile when the api can't sort by when they were deleted, or doesn't return that: a deleted item would then say No
type DeletedProps<P extends ListPath> = 'Deleted' extends keyof ListQuery<P>
  ? { canReadDeleted: 'DeletedOn' extends ListOrderingProperty<P> ? ('deleted' extends keyof ListItem<P> ? boolean : never) : never }
  : { canReadDeleted?: never }

// the list can only be sorted by it while it asks for deleted items, which needs one of their filters, and so the permission
const deletedColumn = {
  isShown: includesDeleted,
  label: 'Deleted',
  property: 'DeletedOn',
  value: (item: Pick<Person, 'deleted'>) => (item.deleted ? <DateTime value={item.deleted.on} /> : 'No'), // a card shows the label too, which alone would say the opposite
} as const

const getSortable = <Item, Property extends string>(columns: readonly Column<Item, Property>[]) => columns.flatMap(({ label, property }) => (property ? [{ label, property }] : []))

// a whole list page: heading, optional filters and "Add", the table with sorting, and the pages; the address keeps the filters, order, page size and page
// maxOrderCount: how many columns it can be sorted by at once; each one decides the order of the items that have the same value in the columns before it
export function ListPage<P extends ListPath>({
  addPath,
  canReadDeleted,
  cards = false,
  columns: ownColumns,
  defaultOrder,
  filters: ownFilters = [],
  heading,
  maxOrderCount = 1,
  name,
  path,
}: {
  addPath?: string
  canReadDeleted?: boolean // adds the filters and the column for deleted items
  cards?: boolean // for a list whose columns don't fit on a phone: a card per row, and "Sort by" instead of the headers, when the list has little room
  columns: readonly Column<ListItem<P>, ListOrderingProperty<P>>[]
  defaultOrder?: NoInfer<Order<ListOrderingProperty<P>>> // the order at the start, if it isn't the first column that can be sorted, ascending
  filters?: readonly NoInfer<FilterOf<P>>[] // only the path decides P
  heading: string
  maxOrderCount?: number
  name: string // of the items, e.g. countries
  path: P // of the api
} & DeletedProps<P>) {
  // the casts: for any P the compiler can't see that a filter of a list is a Filter, nor that an api with deleted items can sort by when they were deleted
  const lastColumn = deletedColumn as unknown as Column<ListItem<P>, ListOrderingProperty<P>> & typeof deletedColumn
  const filters = [...ownFilters, ...(canReadDeleted ? deletedFilters : [])] as readonly Filter[] // what isn't here is ignored in the address
  const { change: changePreference, preference } = useListPreference(path)
  const { change, filterValues, order, pageSize, startIndex } = useListParameters([...getSortable(ownColumns), lastColumn], maxOrderCount, filters, preference.pageSize, defaultOrder)
  const { timeZone } = use(DateFormats) // the one of the dates in the list
  const { data, error, isCurrent, reload } = useApi(
    getListUrl(path, { Asc: order.map((x) => x.ascending), Count: pageSize, IncludeTotalCount: true, OrderBy: order.map((x) => x.property), StartIndex: startIndex, ...toApiValues(filters, filterValues, timeZone) }),
  )

  // also while the data is still the previous one, so that a deleted item is never shown without saying so
  const deletedColumns = includesDeleted(filterValues) || data?.items.some((x) => 'deleted' in x && x.deleted) ? [lastColumn] : []
  const choosable = ownColumns.filter((x, index) => index > 0 && !x.isAction) // the first one names the item, and links to it
  const shownColumns = ownColumns.filter((x) => !choosable.includes(x) || isColumnShown(x, preference))
  const columns = [...shownColumns, ...deletedColumns]
  const sortable = getSortable([...ownColumns, ...deletedColumns]) // hiding a column keeps the order by it
  const offeredToSort = sortable.filter((x) => x.property === order[0].property || columns.some(({ property }) => property === x.property))
  const hasCards = cards || shownColumns.some((x) => x.isExtra) // columns that fit on a phone don't anymore with an extra one

  // shows the page that has the first item of this one, and remembers the size for the next time
  function choosePageSize(pageSize: number, preferences: Partial<ListPreference> = { pageSize }) {
    changePreference(preferences)
    change({ pageSize, startIndex: Math.floor(startIndex / pageSize) * pageSize }, { savesPageSize: true })
  }

  // the clicked column becomes the first one, or changes direction if it already is; the columns clicked before it follow, most recent first
  function sortBy(property: ListOrderingProperty<P>) {
    if (property === lastColumn.property && !includesDeleted(filterValues)) return // it is still there with the previous data, but the new list can't be sorted by it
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
          {choosable.length > 0 && (
            <ColumnsButton
              columns={choosable}
              name={name}
              preference={preference}
              onChange={changePreference}
              onReset={() => choosePageSize(pageSizes[0], { addedColumns: [], hiddenColumns: [], pageSize: undefined })}
            />
          )}
          {addPath && (
            <ListLink to={addPath} className="button primary" fromParent>
              Add
            </ListLink>
          )}
        </div>
      </div>
      <FilterBadges filters={filters} values={filterValues} onChange={(filterValues) => change({ filterValues })} />
      {hasCards && <SortBy columns={offeredToSort} order={order[0]} onSort={sortBy} />}
      {((!data && !error) || (isEmpty && !isCurrent)) && <p>Loading...</p>}
      {error && <ErrorMessage error={error} onRetry={reload} />}
      {data && !isEmpty && (
        <div ref={focusFilterButton} className={hasCards ? 'scrolls' : undefined}>
          <Table caption={`Sorted by ${orderDescription.join(', then ')}`} cards={hasCards} columns={columns} items={data.items} order={order} onSort={sortBy} />
        </div>
      )}
      <Pages
        data={data}
        emptyText={emptyText}
        isEmpty={isEmpty}
        name={name}
        onChange={(startIndex, options) => change({ startIndex }, options)}
        onPageSizeChange={(pageSize) => choosePageSize(pageSize)}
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
