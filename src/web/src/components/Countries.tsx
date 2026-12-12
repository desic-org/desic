import { getUrl, type CountryOrderingProperty } from '../api'
import { useApi } from '../useApi'
import { useListParameters } from '../useListParameters'
import { ErrorMessage } from './ErrorMessage'
import { PageHeading } from './PageHeading'
import { Pages } from './Pages'
import { SearchForm } from './SearchForm'
import { SortableHeader } from './SortableHeader'

const pageSize = 10

const columns: { label: string; property: CountryOrderingProperty }[] = [
  { label: 'Name', property: 'Name' },
  { label: 'Alpha-2', property: 'Alpha2' },
  { label: 'Alpha-3', property: 'Alpha3' },
  { label: 'Number', property: 'IsoId' },
]

export function Countries() {
  const { change, order: [order], search: nameContains, startIndex } = useListParameters(columns, pageSize)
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

  function sortBy(property: CountryOrderingProperty) {
    change({ order: [{ ascending: property !== order.property || !order.ascending, property }] })
  }

  return (
    <section>
      <PageHeading>Countries</PageHeading>
      <SearchForm label="Search countries" search={nameContains} onSearch={(search) => change({ search })} />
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
      <Pages data={data} name="countries" onChange={(startIndex, options) => change({ startIndex }, options)} pageSize={pageSize} startIndex={startIndex} />
    </section>
  )
}
