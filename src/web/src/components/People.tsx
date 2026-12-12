import { Link, useLocation, useNavigate } from 'react-router'
import { getUrl, type PersonOrderingProperty } from '../api'
import type { PageProps } from '../pages'
import { useApi } from '../useApi'
import { useListParameters } from '../useListParameters'
import { CreatePerson } from './CreatePerson'
import { ErrorMessage } from './ErrorMessage'
import { PageHeading } from './PageHeading'
import { Pages } from './Pages'
import type { PersonLinkState } from './PersonDetails'
import { personName } from './personName'
import { SearchForm } from './SearchForm'
import { SortableHeader } from './SortableHeader'

const pageSize = 10

const columns: { label: string; property: PersonOrderingProperty }[] = [
  { label: 'Name', property: 'DisplayName' },
  { label: 'Given name', property: 'GivenName' },
  { label: 'Family name', property: 'FamilyName' },
  { label: 'Created', property: 'CreatedOn' },
]

const dateFormat = new Intl.DateTimeFormat(undefined, { dateStyle: 'medium', timeStyle: 'short' })

// a list that can be searched, and sorted by one column; a person's name links to its page
export function People({ user }: PageProps) {
  const navigate = useNavigate()
  const { pathname, search } = useLocation()
  const linkState: PersonLinkState = { listSearch: search }
  const { change, order: [order], search: nameContains, startIndex } = useListParameters(columns, pageSize)
  const { data, error, reload } = useApi(
    getUrl('/v1/people', {
      query: {
        Asc: [order.ascending],
        Count: pageSize,
        IncludeTotalCount: true,
        NameContains: nameContains || undefined, // undefined leaves it out, which returns all people
        OrderBy: [order.property],
        StartIndex: startIndex,
      },
    }),
  )

  function sortBy(property: PersonOrderingProperty) {
    change({ order: [{ ascending: property !== order.property || !order.ascending, property }] })
  }

  function openCreated(id: string) {
    if (window.location.pathname === pathname) void navigate(`/people/${id}`, { state: linkState }) // not when another page was opened in the meantime
  }

  const orderLabel = columns.find((column) => column.property === order.property)?.label
  return (
    <section>
      <PageHeading>People</PageHeading>
      {user.permissions.includes('people.create') && <CreatePerson onCreated={openCreated} />}
      <SearchForm label="Search people" search={nameContains} onSearch={(search) => change({ search })} />
      {!data && !error && <p>Loading...</p>}
      {error && <ErrorMessage error={error} onRetry={reload} />}
      {data && (
        <table>
          <caption>
            Sorted by {orderLabel} ({order.ascending ? 'ascending' : 'descending'})
          </caption>
          <thead>
            <tr>
              {columns.map(({ label, property }) => (
                <SortableHeader
                  key={property}
                  ascending={property === order.property ? order.ascending : undefined}
                  label={label}
                  onSort={() => sortBy(property)}
                />
              ))}
              <th>User</th>
            </tr>
          </thead>
          <tbody>
            {data.items.map((person) => (
              <tr key={person.id}>
                <td>
                  <Link to={`/people/${person.id}`} state={linkState}>{personName(person)}</Link>
                </td>
                <td>{person.givenName ?? ''}</td>
                <td>{person.familyName ?? ''}</td>
                <td>{dateFormat.format(new Date(person.createdOn))}</td>
                <td>{person.userId ? 'Yes' : 'No'}</td>
              </tr>
            ))}
          </tbody>
        </table>
      )}
      <Pages data={data} name="people" onChange={(startIndex, options) => change({ startIndex }, options)} pageSize={pageSize} startIndex={startIndex} />
    </section>
  )
}
