import { useLocation, useNavigate, useParams } from 'react-router'
import { deleteApi } from '../api'
import type { PageProps } from '../app/pages'
import { Breadcrumb } from '../shared/Breadcrumb'
import { ErrorMessage } from '../shared/ErrorMessage'
import { usePageState } from '../shared/forms/useFormPage'
import { CreatedAndModified } from '../shared/items/CreatedAndModified'
import { DeletedNote } from '../shared/items/DeletedNote'
import { ItemId } from '../shared/items/ItemId'
import { useItem } from '../shared/items/useItem'
import { useQuestion } from '../shared/items/useQuestion'
import { Table } from '../shared/lists/Table'
import { PageHeading } from '../shared/PageHeading'

// one role with its permissions, and a button to delete it for who may manage roles
// also a deleted one for who may see them, and a system role: without the button, because the api refuses every change
export function RoleDetails({ user }: PageProps) {
  const id = useParams().id!
  const location = useLocation()
  const navigate = useNavigate()
  const list = `/roles${usePageState().listSearch ?? ''}` // as it was when the role was chosen
  const can = (permission: string) => user.permissions.includes(permission) // only decides what to show, the api checks them itself
  const { data: role, error, reload } = useItem('/v1/roles/{id}', id, can('roles.read-deleted'))
  const { ask, asking, element: question } = useQuestion()
  const name = role?.name ?? 'Role' // until it is loaded
  const canChange = can('roles.manage') && role !== undefined && !role.isSystem && !role.deleted

  async function remove() {
    await deleteApi('/v1/roles/{id}', { id })
    // not when another page was opened in the meantime; replace, so that going back doesn't show the deleted role
    if (window.location.pathname === location.pathname) void navigate(list, { replace: true })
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
          {canChange && asking !== 'delete' && (
            <div className="actions">
              <button id="delete" className="danger" onClick={() => ask({ buttonId: 'delete', confirmLabel: 'Delete', text: `Delete the role ${name}?`, onConfirm: remove })}>
                Delete role
              </button>
            </div>
          )}
          {question}
          <h2 id="permissions">Permissions</h2>
          {role.permissions.length === 0 ? <p>None</p> : (
            <Table columns={[{ label: 'Permission', value: ({ id: permission }) => permission }]} items={role.permissions.map((x) => ({ id: x }))} labelledBy="permissions" />
          )}
        </>
      )}
    </section>
  )
}
