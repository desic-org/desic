import type { EntityTypeList, EntityTypeOrderingProperty } from '../api'
import { idColumn } from '../shared/lists/dateColumns'
import type { FilterOf } from '../shared/lists/filters'
import { ListLink } from '../shared/lists/ListLink'
import { ListPage } from '../shared/lists/ListPage'
import type { Column } from '../shared/lists/Table'

// without the shared columns and filters of dates: nothing records when and by whom an entity type was created or modified
const columns: Column<EntityTypeList['items'][number], EntityTypeOrderingProperty>[] = [
  { label: 'Name', property: 'Name', value: (entityType) => <ListLink to={`/entity-types/${entityType.id}`}>{entityType.name}</ListLink> },
  { label: 'Key', property: 'Key', value: (entityType) => entityType.key },
  idColumn,
]

const filters: FilterOf<'/v1/entity-types'>[] = [
  { kind: 'text', label: 'Name contains', property: 'NameContains' },
  { kind: 'text', label: 'Key', property: 'Key' },
]

// a list that is only to look at; the name of an entity type links to its page
export function EntityTypes() {
  return <ListPage cards columns={columns} filters={filters} heading="Entity types" name="entity types" path="/v1/entity-types" />
}
