import { Fragment } from 'react'
import { getUrl, type UserOrderingProperty } from '../api'
import { useApi } from '../useApi'
import { useListParameters } from '../useListParameters'
import { ErrorMessage } from './ErrorMessage'
import { PageHeading } from './PageHeading'
import { Pages } from './Pages'
import { SortableHeader } from './SortableHeader'

const maxOrderCount = 3 // the api doesn't accept more
const pageSize = 5

const columns: { label: string; property: UserOrderingProperty }[] = [
  { label: 'Username', property: 'Username' },
  { label: 'Active', property: 'IsActive' },
  { label: 'Created', property: 'CreatedOn' },
]

const dateFormat = new Intl.DateTimeFormat(undefined, { dateStyle: 'medium', timeStyle: 'short' })

// can be sorted by several columns: each one decides the order of the users that have the same value in the columns before it
export function Users() {
  const { change, order, startIndex } = useListParameters(columns, pageSize, maxOrderCount)
  const { data, error, reload } = useApi(
    getUrl('/v1/users', {
      query: {
        Asc: order.map((x) => x.ascending),
        Count: pageSize,
        IncludeTotalCount: true,
        OrderBy: order.map((x) => x.property),
        StartIndex: startIndex,
      },
    }),
  )

  // the clicked column becomes the first one, or changes direction if it already is; the columns clicked before it follow, most recent first
  function sortBy(property: UserOrderingProperty) {
    const current = order.find((x) => x.property === property) ?? { ascending: true, property }
    const clicked = current === order[0] ? { ...current, ascending: !current.ascending } : current
    change({ order: [clicked, ...order.filter((x) => x !== current)].slice(0, maxOrderCount) })
  }

  const orderDescription = order.map((x) => `${columns.find((column) => column.property === x.property)?.label} (${x.ascending ? 'ascending' : 'descending'})`)
  return (
    <section>
      <PageHeading>Users</PageHeading>
      {!data && !error && <p>Loading...</p>}
      {error && <ErrorMessage error={error} onRetry={reload} />}
      {data && (
        <table>
          <caption>Sorted by {orderDescription.join(', then ')}</caption>
          <thead>
            <tr>
              {columns.map(({ label, property }, columnIndex) => {
                const index = order.findIndex((x) => x.property === property)
                return (
                  <Fragment key={property}>
                    <SortableHeader
                      ascending={order[index]?.ascending}
                      label={label}
                      onSort={() => sortBy(property)}
                      position={order.length > 1 ? index + 1 : undefined}
                    />
                    {/* the api can't sort by it */}
                    {columnIndex === 0 && <th>Name</th>}
                  </Fragment>
                )
              })}
            </tr>
          </thead>
          <tbody>
            {data.items.map((user) => (
              <tr key={user.id}>
                <td>{user.username}</td>
                <td>{user.displayName ?? ''}</td>
                <td>{user.isActive ? 'Yes' : 'No'}</td>
                <td>{dateFormat.format(new Date(user.createdOn))}</td>
              </tr>
            ))}
          </tbody>
        </table>
      )}
      <Pages data={data} name="users" onChange={(startIndex, options) => change({ startIndex }, options)} pageSize={pageSize} startIndex={startIndex} />
    </section>
  )
}
