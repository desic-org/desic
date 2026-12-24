import { useRef, useState } from 'react'
import { useParams } from 'react-router'
import { addApi, deleteApi, getUrl, type UserAccess as Access } from '../api'
import type { PageProps } from '../app/pages'
import { usePermissionChoices } from '../roles/usePermissionChoices'
import { Breadcrumb } from '../shared/Breadcrumb'
import { ErrorMessage } from '../shared/ErrorMessage'
import { AddChoice } from '../shared/forms/AddChoice'
import { listStatus } from '../shared/forms/listStatus'
import { usePageState } from '../shared/forms/useFormPage'
import { ItemLink } from '../shared/items/ItemLink'
import { RemoveButton } from '../shared/items/RemoveButton'
import { useQuestion } from '../shared/items/useQuestion'
import { Table, type Column } from '../shared/lists/Table'
import { PageHeading } from '../shared/PageHeading'
import { useApi } from '../shared/useApi'

// what a user can do and why: their roles, and every permission with where it comes from; only who may manage access can change it here, and each change is saved right away
export function UserAccess({ user: currentUser, onOwnAccessChanged }: PageProps) {
  const id = useParams().id!
  const { listSearch } = usePageState()
  const { data: access, error, reload } = useApi(getUrl('/v1/users/{id}/access', { path: { id } }))
  const { ask, asking, element: question } = useQuestion() // one for the whole page, shown above the table that it is about
  const [adding, setAdding] = useState<'permission' | 'role'>() // the form that is open
  const [saving, setSaving] = useState(false) // whether that form is saving
  const addRoleButton = useRef<HTMLButtonElement>(null)
  const addPermissionButton = useRef<HTMLButtonElement>(null)
  const name = access?.username ?? 'User' // until it is loaded
  const isOwn = id.toLowerCase() === currentUser.id // the address can have capitals
  const warning = isOwn ? ' This is your own access.' : ''
  const canManage = currentUser.permissions.includes('users.manage-access')
  const canAdd = canManage && currentUser.permissions.includes('roles.read') // the lists to choose from need it; the api doesn't need it to add something
  const isAskingAboutRole = asking?.startsWith('role-')

  function onChanged() {
    reload()
    if (isOwn) onOwnAccessChanged()
  }

  const roleColumn: Column<Access['roles'][number]> = { label: 'Role', value: (role) => <ItemLink type="role" id={role.id}>{role.name}</ItemLink> }
  const removeRoleColumn: typeof roleColumn = {
    isAction: true,
    label: 'Remove',
    value: (role) => (
      <RemoveButton
        id={`role-${role.id}`}
        label={`Remove role ${role.name}`}
        onClick={() =>
          ask({
            buttonId: `role-${role.id}`,
            confirmLabel: 'Remove',
            text: `Remove the role ${role.name} from ${name}?${warning}`,
            onConfirm: async () => {
              await deleteApi('/v1/users/{id}/roles/{roleId}', { id, roleId: role.id })
              onChanged()
            },
            returnTo: 'roles', // the trash can is gone then
          })
        }
      />
    ),
  }

  const permissionColumns: Column<ReturnType<typeof getPermissionRows>[number]>[] = [
    { label: 'Permission', value: ({ id: permission }) => permission },
    { label: 'From', value: ({ isDirect, roles }) => [...(isDirect ? ['[Direct]'] : []), ...roles].join(', ') },
  ]
  const removePermissionColumn: (typeof permissionColumns)[number] = {
    isAction: true,
    label: 'Remove',
    // only the direct one can be removed here; a role can be called "[Direct]" too, so the text of "From" doesn't decide it
    value: ({ id: permission, isDirect }) =>
      isDirect && (
        <RemoveButton
          id={permission}
          label={`Remove direct permission ${permission}`}
          onClick={() =>
            ask({
              buttonId: permission,
              confirmLabel: 'Remove',
              text: `Remove the direct permission ${permission} from ${name}?${warning}`,
              onConfirm: async () => {
                await deleteApi('/v1/users/{id}/permissions/{permission}', { id, permission })
                onChanged()
              },
              returnTo: 'permissions',
            })
          }
        />
      ),
  }

  return (
    <section>
      <Breadcrumb items={[{ label: 'Users', to: `/users${listSearch ?? ''}` }, { label: name, to: `/users/${id}`, state: { listSearch } }]} current="Access" />
      <PageHeading>{`Access of ${name}`}</PageHeading>
      {error && <ErrorMessage error={error} onRetry={reload} />}
      {access && (
        <>
          <div className="page-header">
            <h2 id="roles" tabIndex={-1}>Roles</h2>
            {canAdd && <button ref={addRoleButton} aria-expanded={adding === 'role'} disabled={saving} onClick={() => setAdding(adding === 'role' ? undefined : 'role')}>Add role</button>}
          </div>
          {canAdd && adding === 'role' && (
            <AddRole
              given={access.roles.map((role) => role.id)}
              saving={saving}
              setSaving={setSaving}
              onAdd={async (roleId) => {
                await addApi('/v1/users/{id}/roles/{roleId}', { id, roleId })
                onChanged()
              }}
              onClose={() => {
                setAdding(undefined)
                addRoleButton.current?.focus()
              }}
            />
          )}
          {isAskingAboutRole && question}
          {access.roles.length === 0 ? <p>None</p> : <Table cards columns={canManage ? [roleColumn, removeRoleColumn] : [roleColumn]} items={access.roles} labelledBy="roles" />}

          <div className="page-header">
            <h2 id="permissions" tabIndex={-1}>Permissions</h2>
            {canAdd && <button ref={addPermissionButton} aria-expanded={adding === 'permission'} disabled={saving} onClick={() => setAdding(adding === 'permission' ? undefined : 'permission')}>Add permission</button>}
          </div>
          {canAdd && adding === 'permission' && (
            <AddPermission
              given={access.directPermissions}
              saving={saving}
              setSaving={setSaving}
              onAdd={async (permission) => {
                await addApi('/v1/users/{id}/permissions/{permission}', { id, permission })
                onChanged()
              }}
              onClose={() => {
                setAdding(undefined)
                addPermissionButton.current?.focus()
              }}
            />
          )}
          {!isAskingAboutRole && question}
          {access.permissions.length === 0 ? <p>None</p> : <Table cards columns={canManage ? [...permissionColumns, removePermissionColumn] : permissionColumns} items={getPermissionRows(access)} labelledBy="permissions" />}
        </>
      )}
    </section>
  )
}

// every permission with where it comes from: given directly, and the names of the roles that have it
function getPermissionRows({ directPermissions, permissions, roles }: Access) {
  return permissions.map((id) => ({ id, isDirect: directPermissions.includes(id), roles: roles.filter((role) => role.permissions.includes(id)).map((role) => role.name) }))
}

// components of their own, so that the lists to choose from are only loaded when the form is opened
interface AddProps {
  given: readonly string[] // what the user already has, which isn't offered
  onAdd: (value: string) => Promise<void>
  onClose: () => void
  saving: boolean
  setSaving: (saving: boolean) => void
}

const maxRoles = 100 // the api returns no more at once

function AddRole({ given, ...props }: AddProps) {
  const roles = useApi(getUrl('/v1/roles', { query: { Count: maxRoles, IncludeTotalCount: true } }))
  const choices = (roles.data?.items ?? []).filter((role) => !given.includes(role.id)).map((role) => ({ text: role.name, value: role.id }))
  const note = (roles.data?.totalCount ?? 0) > maxRoles ? `Only the first ${maxRoles} roles by name are in the list.` : undefined
  return <AddChoice choices={choices} label="Role" note={note} status={listStatus(roles)} {...props} />
}

function AddPermission({ given, ...props }: AddProps) {
  return <AddChoice {...usePermissionChoices(given)} label="Permission" {...props} />
}
