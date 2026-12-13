import { getUrl, type CountryList, type CountryOrderingProperty } from '../api'
import { ListPage } from './ListPage'
import type { Column } from './Table'

const columns: Column<CountryList['items'][number], CountryOrderingProperty>[] = [
  { label: 'Name', property: 'Name', value: (country) => country.name },
  { label: 'Alpha-2', property: 'Alpha2', value: (country) => country.alpha2.toUpperCase() },
  { label: 'Alpha-3', property: 'Alpha3', value: (country) => country.alpha3.toUpperCase() },
  { label: 'Number', property: 'IsoId', value: (country) => String(country.isoId).padStart(3, '0') },
]

export function Countries() {
  return (
    <ListPage
      columns={columns}
      getUrl={(query, search) => getUrl('/v1/iso3166-countries', { query: { ...query, NameContains: search } })}
      heading="Countries"
      name="countries"
      searchLabel="Search countries"
    />
  )
}
