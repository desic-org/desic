import type { LabelList, LabelOrderingProperty } from '../api'
import { createdByColumn, createdColumn, idColumn, modifiedByColumn, modifiedColumn } from '../shared/lists/dateColumns'
import { createdFilters, modifiedFilters, type FilterOf } from '../shared/lists/filters'
import { ListLink } from '../shared/lists/ListLink'
import { ListPage } from '../shared/lists/ListPage'
import type { Column } from '../shared/lists/Table'

const columns: Column<LabelList['items'][number], LabelOrderingProperty>[] = [
  { label: 'Name', property: 'Name', value: (label) => <ListLink to={`/labels/${label.id}`}>{label.name}</ListLink> },
  createdColumn,
  createdByColumn,
  modifiedColumn,
  modifiedByColumn,
  idColumn,
]

const filters: FilterOf<'/v1/labels'>[] = [{ kind: 'text', label: 'Name contains', property: 'NameContains' }, ...createdFilters, ...modifiedFilters]

// a list that is only to look at; the name of a label links to its page
export function Labels() {
  return <ListPage cards columns={columns} filters={filters} heading="Labels" name="labels" path="/v1/labels" />
}
