import type { UserList, UserOrderingProperty } from '../api'
import type { PageProps } from '../app/pages'
import { roleSearch } from '../roles/roleSearch'
import { createdByColumn, createdColumn, idColumn, modifiedByColumn, modifiedColumn } from '../shared/lists/dateColumns'
import { createdFilters, modifiedFilters, type FilterOf } from '../shared/lists/filters'
import { ListLink } from '../shared/lists/ListLink'
import { ListPage } from '../shared/lists/ListPage'
import type { Column } from '../shared/lists/Table'

const columns: Column<UserList['items'][number], UserOrderingProperty>[] = [
  { label: 'Username', property: 'Username', value: (user) => <ListLink to={`/users/${user.id}`}>{user.username}</ListLink> },
  { label: 'Name', value: (user) => user.displayName }, // the api can't sort by it
  { label: 'Active', property: 'IsActive', value: (user) => (user.isActive ? 'Yes' : 'No') },
  createdColumn,
  createdByColumn,
  modifiedColumn,
  modifiedByColumn,
  idColumn,
]

const filters: FilterOf<'/v1/users'>[] = [
  { kind: 'text', label: 'Username contains', property: 'UsernameContains' },
  { kind: 'yesNo', label: 'Active', property: 'IsActive' },
  ...createdFilters,
  ...modifiedFilters,
]

// only for who may see access, because it shows who has which role (the api refuses it otherwise), and may see roles, to choose one and to show its name; the page of a role links to it
const roleFilter = { kind: 'item', label: 'Role', property: 'RoleId', search: roleSearch } as const satisfies FilterOf<'/v1/users'>

// can be sorted by several columns (the api doesn't accept more than three); a username links to the page of the user
export function Users({ user }: PageProps) {
  const canFilterByRole = ['roles.read', 'users.read-access'].every((permission) => user.permissions.includes(permission))
  return (
    <ListPage
      canReadDeleted={user.permissions.includes('users.read-deleted')}
      cards
      columns={columns}
      filters={canFilterByRole ? [roleFilter, ...filters] : filters}
      heading="Users"
      maxOrderCount={3}
      name="users"
      path="/v1/users"
    />
  )
}
