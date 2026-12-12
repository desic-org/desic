import { useState, type SubmitEvent } from 'react'
import { getUrl, type CountryOrderingProperty } from '../api'
import { useApi } from '../useApi'
import { ErrorMessage } from './ErrorMessage'
import { PageHeading } from './PageHeading'
import { Pages } from './Pages'
import { SortableHeader } from './SortableHeader'
import { TextField } from './TextField'

const pageSize = 10

const columns: { label: string; property: CountryOrderingProperty }[] = [
  { label: 'Name', property: 'Name' },
  { label: 'Alpha-2', property: 'Alpha2' },
  { label: 'Alpha-3', property: 'Alpha3' },
  { label: 'Number', property: 'IsoId' },
]

export function Countries() {
  const [searchText, setSearchText] = useState('') // what was typed, only used after submitting it
  const [nameContains, setNameContains] = useState('')
  const [order, setOrder] = useState({ ascending: true, property: columns[0].property })
  const [startIndex, setStartIndex] = useState(0)
  const { data, error, reload } = useApi(
    getUrl('/v1/iso3166-countries', {
      query: {
        Asc: [order.ascending],
        Count: pageSize,
        IncludeTotalCount: true,
        NameContains: nameContains || undefined, // undefined leaves it out, which returns all countries
        OrderBy: [order.property],
        StartIndex: startIndex,
      },
    }),
  )

  // the api searches and sorts all countries, not only the ones on this page, so both start again at the first page
  function search(event: SubmitEvent) {
    event.preventDefault()
    setNameContains(searchText.trim())
    setStartIndex(0)
  }

  function sortBy(property: CountryOrderingProperty) {
    setOrder({ ascending: property !== order.property || !order.ascending, property })
    setStartIndex(0)
  }

  return (
    <section>
      <PageHeading>Countries</PageHeading>
      <form role="search" aria-label="Search countries" onSubmit={search}>
        <TextField label="Name contains" type="search" value={searchText} onChange={(event) => setSearchText(event.target.value)} />
        <button>Search</button>
      </form>
      {!data && !error && <p>Loading...</p>}
      {error && <ErrorMessage error={error} onRetry={reload} />}
      {data && (
        <table>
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
            </tr>
          </thead>
          <tbody>
            {data.items.map((country) => (
              <tr key={country.id}>
                <td>{country.name}</td>
                <td>{country.alpha2.toUpperCase()}</td>
                <td>{country.alpha3.toUpperCase()}</td>
                <td>{String(country.isoId).padStart(3, '0')}</td>
              </tr>
            ))}
          </tbody>
        </table>
      )}
      <Pages data={data} name="countries" onChange={setStartIndex} pageSize={pageSize} startIndex={startIndex} />
    </section>
  )
}
