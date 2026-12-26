import { useRef, useState, type ComponentProps } from 'react'
import { Link, useLocation, useNavigate, useParams } from 'react-router'
import { addApi, deleteApi } from '../api'
import type { PageProps } from '../app/pages'
import { Breadcrumb } from '../shared/Breadcrumb'
import { ErrorMessage } from '../shared/ErrorMessage'
import { focusOrHeading } from '../shared/focusOrHeading'
import { AddChoice } from '../shared/forms/AddChoice'
import { usePageState, type PageState } from '../shared/forms/useFormPage'
import { CreatedAndModified } from '../shared/items/CreatedAndModified'
import { DeletedNote } from '../shared/items/DeletedNote'
import { ItemId } from '../shared/items/ItemId'
import { RemoveButton } from '../shared/items/RemoveButton'
import { useItem } from '../shared/items/useItem'
import { useQuestion } from '../shared/items/useQuestion'
import { Table, type Column } from '../shared/lists/Table'
import { PageHeading } from '../shared/PageHeading'
import { useSystemMode } from '../shared/systemMode'
import { usePermissionChoices } from './usePermissionChoices'

const permissionColumn: Column<{ id: string }> = { label: 'Permission', value: ({ id }) => id }

// one role with its permissions, which who may manage roles adds and removes here, each saved right away, and buttons to rename and delete it
// also a deleted one for who may see them, and a system role: without these buttons, because the api refuses every change
export function RoleDetails({ user, onOwnAccessChanged }: PageProps) {
  const id = useParams().id!
  const location = useLocation()
  const navigate = useNavigate()
  const { listSearch } = usePageState()
  const list = `/roles${listSearch ?? ''}` // as it was when the role was chosen
  const can = (permission: string) => user.permissions.includes(permission) // only decides what to show, the api checks them itself
  const { data: role, error, etag, reload } = useItem('/v1/roles/{id}', id, can('roles.read-deleted'))
  const { ask, asking, element: question } = useQuestion() // one for the whole page, shown at what it is about
  const [adding, setAdding] = useState(false) // whether the form to add a permission is open
  const keepsForm = useSystemMode() === 'ReadOnly' // a form that is open then stays, although the user can no longer open it
  const [saving, setSaving] = useState(false) // whether that form is saving
  const addButton = useRef<HTMLButtonElement>(null)
  const name = role?.name ?? 'Role' // until it is loaded
  const canChange = can('roles.manage') && role !== undefined && !role.isSystem && !role.deleted

  const canSeeUsers = can('users.read') && can('users.read-access') && !role?.deleted // the filter doesn't find the users of a deleted role

  function onPermissionsChanged() {
    reload()
    onOwnAccessChanged() // the user can have this role themselves, which the site doesn't know
  }

  async function removePermission(permission: string) {
    await deleteApi('/v1/roles/{id}/permissions/{permission}', { id, permission })
    onPermissionsChanged()
  }

  async function remove() {
    await deleteApi('/v1/roles/{id}', { id })
    // not when another page was opened in the meantime; replace, so that going back doesn't show the deleted role
    if (window.location.pathname === location.pathname) void navigate(list, { replace: true })
  }

  const removeColumn: Column<{ id: string }> = {
    isAction: true,
    label: 'Remove',
    value: ({ id: permission }) => (
      <RemoveButton
        id={permission}
        label={`Remove permission ${permission}`}
        onClick={() =>
          ask({
            buttonId: permission,
            confirmLabel: 'Remove',
            text: `Remove the permission ${permission} from ${name}? Users who only have it from this role lose it.`,
            onConfirm: () => removePermission(permission),
            returnTo: 'permissions', // the trash can is gone then
          })
        }
      />
    ),
  }

  return (
    <section>
      <Breadcrumb items={[{ label: 'Roles', to: list }]} current={name} />
      <PageHeading>{name}</PageHeading>
      {error && <ErrorMessage error={error} onRetry={reload} />}
      {role && (
        <>
          <DeletedNote item={role} />
          <dl>
            <dt>Name</dt>
            <dd>{role.name}</dd>
            <CreatedAndModified item={role} />
            <ItemId id={role.id} />
          </dl>
          {role.isSystem && <p>This role has every permission, and can't be changed or deleted.</p>}
          {(canChange || canSeeUsers) && (
            <div className="actions">
              {canChange && etag && (
                <Link className="button" to={`/roles/${id}/edit`} state={{ fromParent: true, listSearch } satisfies PageState}>
                  Edit
                </Link>
              )}
              {canSeeUsers && (
                <Link className="button" to={`/users?${new URLSearchParams({ roleId: role.id })}`}>
                  Users with this role
                </Link>
              )}
              {canChange && asking !== 'delete' && (
                <button id="delete" className="danger" onClick={() => ask({ buttonId: 'delete', confirmLabel: 'Delete', text: `Delete the role ${name}?`, onConfirm: remove })}>
                  Delete role
                </button>
              )}
            </div>
          )}
          {asking === 'delete' && question}
          <div className="page-header">
            <h2 id="permissions" tabIndex={-1}>Permissions</h2>
            {canChange && <button ref={addButton} aria-expanded={adding} disabled={saving} onClick={() => setAdding(!adding)}>Add permission</button>}
          </div>
          {(canChange || keepsForm) && adding && (
            <AddPermission
              given={role.permissions}
              saving={saving}
              setSaving={setSaving}
              onAdd={async (permission) => {
                await addApi('/v1/roles/{id}/permissions/{permission}', { id, permission })
                onPermissionsChanged()
              }}
              onClose={() => {
                setAdding(false)
                focusOrHeading(addButton.current)
              }}
            />
          )}
          {asking !== 'delete' && question}
          {role.permissions.length === 0 ? <p>None</p> : (
            <Table columns={canChange ? [permissionColumn, removeColumn] : [permissionColumn]} items={role.permissions.map((x) => ({ id: x }))} labelledBy="permissions" />
          )}
        </>
      )}
    </section>
  )
}

// a component of its own, so that the permissions to choose from are only loaded when the form is opened
function AddPermission(props: Pick<ComponentProps<typeof AddChoice>, 'given' | 'onAdd' | 'onClose' | 'saving' | 'setSaving'>) {
  return <AddChoice {...usePermissionChoices()} label="Permission" {...props} />
}
