import type { UserList, UserOrderingProperty } from '../api'
import { createdFilters, modifiedFilters, type FilterOf } from '../filters'
import type { PageProps } from '../pages'
import { DateTime } from './DateTime'
import { ListLink } from './ListLink'
import { ListPage } from './ListPage'
import type { Column } from './Table'

const columns: Column<UserList['items'][number], UserOrderingProperty>[] = [
  { label: 'Username', property: 'Username', value: (user) => <ListLink to={`/users/${user.id}`}>{user.username}</ListLink> },
  { label: 'Name', value: (user) => user.displayName }, // the api can't sort by it
  { label: 'Active', property: 'IsActive', value: (user) => (user.isActive ? 'Yes' : 'No') },
  { label: 'Created', property: 'CreatedOn', value: (user) => <DateTime value={user.created.on} /> },
  { label: 'Modified', property: 'ModifiedOn', value: (user) => <DateTime value={user.modified.on} /> },
]

const filters: FilterOf<'/v1/users'>[] = [
  { kind: 'text', label: 'Username contains', property: 'UsernameContains' },
  { kind: 'yesNo', label: 'Active', property: 'IsActive' },
  ...createdFilters,
  ...modifiedFilters,
]

// can be sorted by several columns (the api doesn't accept more than three); a username links to the page of the user
export function Users({ user }: PageProps) {
  return (
    <ListPage
      canReadDeleted={user.permissions.includes('users.read-deleted')}
      cards
      columns={columns}
      filters={filters}
      heading="Users"
      maxOrderCount={3}
      name="users"
      pageSize={5}
      path="/v1/users"
    />
  )
}
