import type { ReactNode } from 'react'
import type { UserAccess } from '../api'
import { ItemLink } from '../shared/items/ItemLink'
import { Table, type Column } from '../shared/lists/Table'

type Role = UserAccess['roles'][number]

// a permission with where it comes from: given directly, and the names of the roles that have it
interface Permission {
  id: string
  isDirect: boolean
  roles: string[]
}

// what a page adds to one of the tables to change it
interface Changes<Item> {
  above?: ReactNode // between the heading and the table, e.g. a form
  button?: ReactNode // next to the heading
  column: Column<Item> | undefined // with the trash cans
}

const roleColumns: Column<Role>[] = [{ label: 'Role', value: (role) => <ItemLink type="role" id={role.id}>{role.name}</ItemLink> }]
const permissionColumns: Column<Permission>[] = [
  { label: 'Permission', value: ({ id: permission }) => permission },
  { label: 'From', value: ({ isDirect, roles }) => [...(isDirect ? ['[Direct]'] : []), ...roles].join(', ') },
]

// what a user can do and why: their roles, and every permission with where it comes from; without changes there is nothing to change it
export function AccessTables({ access, permissionChanges, roleChanges }: { access: UserAccess; permissionChanges?: Changes<Permission>; roleChanges?: Changes<Role> }) {
  const permissions = access.permissions.map((id) => ({
    id,
    isDirect: access.directPermissions.includes(id),
    roles: access.roles.filter((role) => role.permissions.includes(id)).map((role) => role.name),
  }))
  return (
    <>
      <AccessTable changes={roleChanges} columns={roleColumns} heading="Roles" id="roles" items={access.roles} />
      <AccessTable changes={permissionChanges} columns={permissionColumns} heading="Permissions" id="permissions" items={permissions} />
    </>
  )
}

function AccessTable<Item extends { id: string }>({ changes, columns, heading, id, items }: { changes?: Changes<Item>; columns: Column<Item>[]; heading: string; id: string; items: Item[] }) {
  return (
    <>
      <div className="page-header">
        <h2 id={id} tabIndex={-1}>{heading}</h2>
        {changes?.button}
      </div>
      {changes?.above}
      {items.length === 0 ? <p>None</p> : <Table cards columns={changes?.column ? [...columns, changes.column] : columns} items={items} labelledBy={id} />}
    </>
  )
}
