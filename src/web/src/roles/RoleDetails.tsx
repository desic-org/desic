import { useState } from 'react'
import { Link, useLocation, useNavigate, useParams } from 'react-router'
import { deleteApi, postChanges, type Role } from '../api'
import type { PageProps } from '../app/pages'
import { Breadcrumb } from '../shared/Breadcrumb'
import { ErrorMessage } from '../shared/ErrorMessage'
import { usePageState, type PageState } from '../shared/forms/useFormPage'
import { ChangesBar } from '../shared/items/ChangesBar'
import { CreatedAndModified } from '../shared/items/CreatedAndModified'
import { DeletedNote } from '../shared/items/DeletedNote'
import { ItemId } from '../shared/items/ItemId'
import { useItem } from '../shared/items/useItem'
import { useLeaveQuestion } from '../shared/items/useLeaveQuestion'
import { countMarks, describe, useMarks } from '../shared/items/useMarks'
import { useQuestion } from '../shared/items/useQuestion'
import { useSaveMarks } from '../shared/items/useSaveMarks'
import { PageHeading } from '../shared/PageHeading'
import { RolePermissions } from './RolePermissions'
import { useUsersOfRole } from './useUsersOfRole'

const without = (permissions: readonly string[], others: readonly string[]) => permissions.filter((x) => !others.includes(x)).map((id) => ({ id }))

// one role with its permissions, and buttons to rename and delete it; who may manage roles marks permissions to be added and removed, which "Save" saves together
// also a deleted one for who may see them, and a system role: without the buttons to change it, because the api refuses every change
export function RoleDetails({ user, onOwnAccessChanged }: PageProps) {
  const id = useParams().id!
  const location = useLocation()
  const navigate = useNavigate()
  const { listSearch } = usePageState()
  const list = `/roles${listSearch ?? ''}` // as it was when the role was chosen
  const can = (permission: string) => user.permissions.includes(permission) // only decides what to show, the api checks them itself
  const loaded = useItem('/v1/roles/{id}', id, can('roles.read-deleted'))
  const { data: role, error, etag, reload } = loaded
  const { ask, asking, element: deleteQuestion } = useQuestion()
  const permissions = useMarks()
  const { allowLeaving, element: leaveQuestion } = useLeaveQuestion(permissions.count > 0)
  const [adding, setAdding] = useState(false) // whether the field to add a permission is open
  const name = role?.name ?? 'Role' // until it is loaded
  const canChange = can('roles.manage') && role !== undefined && !role.isSystem && !role.deleted
  const canSeeUsers = can('users.read') && can('users.read-access')
  const isActive = role !== undefined && !role.deleted // the filter doesn't find the users of a deleted role
  const users = useUsersOfRole(id, canSeeUsers && isActive)

  const saving = useSaveMarks<Role>({
    // everyone who has the role gets what is added, and the ETag doesn't say who that is
    check: async () => (permissions.added.length > 0 ? users.check() : undefined),
    clear: permissions.clear,
    compare: (before, after) => ({
      changes: [...describe(without(after.permissions, before.permissions), 'permission', 'added'), ...describe(without(before.permissions, after.permissions), 'permission', 'removed')],
      left: permissions.keep((permission, kind) => after.permissions.includes(permission.id) === (kind === 'removed')),
    }),
    count: permissions.count,
    getName: (role) => role.name,
    isDeleted: (role) => role.deleted != null,
    loaded,
    onSaved: () => {
      setAdding(false)
      onOwnAccessChanged() // the user can have this role themselves, which the site doesn't know
    },
    send: (etag) => postChanges('/v1/roles/{id}/permissions/changes', { id }, { addPermissions: permissions.added.map((x) => x.id), removePermissions: permissions.removed.map((x) => x.id) }, etag),
  })

  async function remove() {
    await deleteApi('/v1/roles/{id}', { id })
    // not when another page was opened in the meantime; replace, so that going back doesn't show the deleted role
    if (window.location.pathname !== location.pathname) return
    allowLeaving()
    void navigate(list, { replace: true })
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
          {(canChange || (canSeeUsers && isActive)) && (
            <div className="actions">
              {canChange && etag && (
                <Link className="button" to={`/roles/${id}/edit`} state={{ fromParent: true, listSearch } satisfies PageState}>
                  Edit
                </Link>
              )}
              {canSeeUsers && isActive && (
                <Link className="button" to={`/users?${new URLSearchParams({ roleId: role.id })}`}>
                  Users with this role
                </Link>
              )}
              {canChange && asking !== 'delete' && (
                <button id="delete" className="danger" disabled={saving.isBusy} onClick={() => ask({ buttonId: 'delete', confirmLabel: 'Delete', text: `Delete the role ${name}?`, onConfirm: remove })}>
                  Delete role
                </button>
              )}
            </div>
          )}
          {deleteQuestion}
          <RolePermissions adding={adding} canChange={canChange} disabled={saving.isBusy} marks={permissions} permissions={role.permissions} setAdding={setAdding} onChange={() => saving.setOutcome(undefined)}>
            {isActive && !canSeeUsers && <p>You can't see how many users have this role</p>}
            {users.text && <p>{users.text}</p>}
            {users.error && <ErrorMessage error={users.error} text="The users with this role couldn't be loaded." onRetry={users.reload} />}
          </RolePermissions>
        </>
      )}
      <ChangesBar counts={countMarks('permission', permissions)} isWaiting={permissions.added.length > 0 && users.isLoading} question={leaveQuestion} saving={saving} onUndoAll={permissions.clear} />
    </section>
  )
}
