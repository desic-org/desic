import type { UserList, UserOrderingProperty } from '../api'
import { createdFilters, modifiedFilters, type FilterOf } from '../filters'
import { DateTime } from './DateTime'
import { ListPage } from './ListPage'
import type { Column } from './Table'

const columns: Column<UserList['items'][number], UserOrderingProperty>[] = [
  { label: 'Username', property: 'Username', value: (user) => user.username },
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

// can be sorted by several columns (the api doesn't accept more than three)
export function Users() {
  return <ListPage cards columns={columns} filters={filters} heading="Users" maxOrderCount={3} name="users" pageSize={5} path="/v1/users" />
}
