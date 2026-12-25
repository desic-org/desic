import type { RoleList, RoleOrderingProperty } from '../api'
import type { PageProps } from '../app/pages'
import { createdByColumn, createdColumn, idColumn, modifiedByColumn, modifiedColumn } from '../shared/lists/dateColumns'
import { createdFilters, modifiedFilters, type FilterOf } from '../shared/lists/filters'
import { ListLink } from '../shared/lists/ListLink'
import { ListPage } from '../shared/lists/ListPage'
import type { Column } from '../shared/lists/Table'

const columns: Column<RoleList['items'][number], RoleOrderingProperty>[] = [
  { label: 'Name', property: 'Name', value: (role) => <ListLink to={`/roles/${role.id}`}>{role.name}</ListLink> },
  createdColumn,
  createdByColumn,
  modifiedColumn,
  modifiedByColumn,
  idColumn,
]

const filters: FilterOf<'/v1/roles'>[] = [{ kind: 'text', label: 'Name contains', property: 'NameContains' }, ...createdFilters, ...modifiedFilters]

// a list that can be filtered, and sorted by one column; the name of a role links to its page
export function Roles({ user }: PageProps) {
  return (
    <ListPage
      addPath={user.permissions.includes('roles.manage') ? '/roles/new' : undefined}
      canReadDeleted={user.permissions.includes('roles.read-deleted')}
      cards
      columns={columns}
      filters={filters}
      heading="Roles"
      name="roles"
      path="/v1/roles"
    />
  )
}
