import type { CountryList, CountryOrderingProperty } from '../api'
import { createdByColumn, createdColumn, idColumn, modifiedByColumn, modifiedColumn } from '../shared/lists/dateColumns'
import type { FilterOf } from '../shared/lists/filters'
import { ListPage } from '../shared/lists/ListPage'
import type { Column } from '../shared/lists/Table'

const columns: Column<CountryList['items'][number], CountryOrderingProperty>[] = [
  { label: 'Name', property: 'Name', value: (country) => country.name },
  { label: 'Alpha-2', property: 'Alpha2', value: (country) => country.alpha2.toUpperCase() },
  { label: 'Alpha-3', property: 'Alpha3', value: (country) => country.alpha3.toUpperCase() },
  { label: 'Number', property: 'IsoId', value: (country) => String(country.isoId).padStart(3, '0') },
  // nearly all countries have the same dates, so these are extra here
  { ...createdColumn, isExtra: true },
  createdByColumn,
  { ...modifiedColumn, isExtra: true },
  modifiedByColumn,
  idColumn,
]

const filters: FilterOf<'/v1/iso3166-countries'>[] = [
  { kind: 'text', label: 'Name contains', property: 'NameContains' },
  { kind: 'text', label: 'Alpha-2', property: 'Alpha2' },
  { kind: 'text', label: 'Alpha-3', property: 'Alpha3' },
  { kind: 'number', label: 'Number', property: 'IsoId' },
]

export function Countries() {
  return <ListPage columns={columns} filters={filters} heading="Countries" name="countries" path="/v1/iso3166-countries" />
}
