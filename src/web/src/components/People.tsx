import { useState, type SubmitEvent } from 'react'
import { getUrl, type PersonOrderingProperty } from '../api'
import { useApi } from '../useApi'
import { ErrorMessage } from './ErrorMessage'
import { Pages } from './Pages'
import { personName } from './personName'
import { SortableHeader } from './SortableHeader'
import { TextField } from './TextField'

const pageSize = 10

const columns: { label: string; property: PersonOrderingProperty }[] = [
  { label: 'Name', property: 'DisplayName' },
  { label: 'Given name', property: 'GivenName' },
  { label: 'Family name', property: 'FamilyName' },
  { label: 'Created', property: 'CreatedOn' },
]

const dateFormat = new Intl.DateTimeFormat(undefined, { dateStyle: 'medium', timeStyle: 'short' })

// a list that can be searched, and sorted by one column; choosing a person reports its id
export function People({ onSelect }: { onSelect: (id: string) => void }) {
  const [searchText, setSearchText] = useState('') // what was typed, only used after submitting it
  const [nameContains, setNameContains] = useState('')
  const [order, setOrder] = useState({ ascending: true, property: columns[0].property })
  const [startIndex, setStartIndex] = useState(0)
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

  // the api searches and sorts all people, not only the ones on this page, so both start again at the first page
  function search(event: SubmitEvent) {
    event.preventDefault()
    setNameContains(searchText.trim())
    setStartIndex(0)
  }

  function sortBy(property: PersonOrderingProperty) {
    setOrder({ ascending: property !== order.property || !order.ascending, property })
    setStartIndex(0)
  }

  if (!data && !error) return <p>Loading...</p>

  const orderLabel = columns.find((column) => column.property === order.property)?.label
  return (
    <>
      <form role="search" aria-label="Search people" onSubmit={search}>
        <TextField label="Name contains" type="search" value={searchText} onChange={(event) => setSearchText(event.target.value)} />
        <button>Search</button>
      </form>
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
              <th>Login</th>
            </tr>
          </thead>
          <tbody>
            {data.items.map((person) => (
              <tr key={person.id}>
                <td>
                  <button onClick={() => onSelect(person.id)}>{personName(person)}</button>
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
      <Pages data={data} name="people" onChange={setStartIndex} pageSize={pageSize} startIndex={startIndex} />
    </>
  )
}
