import { useRef, useState, type ComponentProps } from 'react'
import { useParams } from 'react-router'
import { ApiError, getApi, getUrl, postChanges, type UserAccess as Access } from '../api'
import type { PageProps } from '../app/pages'
import { roleSearch } from '../roles/roleSearch'
import { usePermissionChoices } from '../roles/usePermissionChoices'
import { Breadcrumb } from '../shared/Breadcrumb'
import { ErrorMessage } from '../shared/ErrorMessage'
import { focusOrHeading } from '../shared/focusOrHeading'
import { MarkChoice } from '../shared/forms/MarkChoice'
import { usePageState } from '../shared/forms/useFormPage'
import { ChangesBar } from '../shared/items/ChangesBar'
import { MarkButton } from '../shared/items/Mark'
import { useLeaveQuestion } from '../shared/items/useLeaveQuestion'
import { countMarks, quote, useMarks } from '../shared/items/useMarks'
import { useSaveMarks } from '../shared/items/useSaveMarks'
import { PageHeading } from '../shared/PageHeading'
import { useApi } from '../shared/useApi'
import { describeAccessChanges } from './accessChanges'
import { AccessTables, type RoleOfUser } from './AccessTables'

const maxRoles = 100 // the api returns no more at once

const idsOf = (items: readonly { id: string }[]) => items.map((x) => x.id)
const isSame = (some: readonly string[], others: readonly string[]) => some.length === others.length && some.every((x) => others.includes(x))
const noLongerExists = (names: string[]) => `${quote(names)} ${names.length === 1 ? "doesn't exist anymore. Undo it" : "don't exist anymore. Undo them"} and save again.`

async function loadRole(id: string, signal?: AbortSignal): Promise<RoleOfUser> {
  const { data } = await getApi(getUrl('/v1/roles/{id}', { path: { id } }), signal)
  return { id, name: data.name, permissions: data.permissions }
}

// what a user can do and why; only who may manage access can change it here: every change is marked in the tables first, and "Save" saves them together
export function UserAccess({ user: currentUser, onOwnAccessChanged }: PageProps) {
  const id = useParams().id!
  const { listSearch } = usePageState()
  const loaded = useApi(getUrl('/v1/users/{id}/access', { path: { id } }))
  const { data: access, error, reload } = loaded
  const roles = useMarks<RoleOfUser>()
  const permissions = useMarks()
  const count = roles.count + permissions.count
  const question = useLeaveQuestion(count > 0)
  const [adding, setAdding] = useState<'permission' | 'role'>() // the field that is open
  const [loadingRoles, setLoadingRoles] = useState<string[]>([]) // the ids of the ones that were chosen, and are marked once their permissions are known
  const [roleError, setRoleError] = useState<{ error: ApiError; name: string }>() // of the last one that couldn't be loaded
  const loadingController = useRef<AbortController>(null)
  const addRoleButton = useRef<HTMLButtonElement>(null)
  const addPermissionButton = useRef<HTMLButtonElement>(null)
  const name = access?.username ?? 'User' // until it is loaded
  const isOwn = id.toLowerCase() === currentUser.id // the address can have capitals
  const canManage = currentUser.permissions.includes('users.manage-access')
  const canAdd = canManage && currentUser.permissions.includes('roles.read') // the lists to choose from need it; the api doesn't need it to add something

  function clear() {
    loadingController.current?.abort()
    setLoadingRoles([])
    roles.clear()
    permissions.clear()
  }

  const saving = useSaveMarks<Access>({
    check: checkRoles,
    clear,
    compare: (before, after) => ({
      changes: describeAccessChanges(before, after),
      left:
        roles.keep((role, kind) => idsOf(after.roles).includes(role.id) === (kind === 'removed')) +
        permissions.keep((permission, kind) => after.directPermissions.includes(permission.id) === (kind === 'removed')),
    }),
    count,
    getName: (access) => access.username,
    loaded,
    onSaved: () => {
      setAdding(undefined)
      if (isOwn) onOwnAccessChanged()
    },
    send: async (etag) => {
      try {
        const body = { addPermissions: idsOf(permissions.added), addRoleIds: idsOf(roles.added), removePermissions: idsOf(permissions.removed), removeRoleIds: idsOf(roles.removed) }
        await postChanges('/v1/users/{id}/access/changes', { id }, body, etag)
      } catch (error) {
        // a role was deleted after checkRoles; the api only knows its id
        const deleted = roles.added.filter((_, i) => error instanceof ApiError && error.errors[`AddRoleIds[${i}]`])
        throw deleted.length > 0 ? new ApiError(400, { detail: noLongerExists(deleted.map((x) => x.name)) }) : error
      }
    },
  })
  const isBusy = saving.isBusy

  // the ETag is about what the user has, so a role that is marked to be added is loaded again: its permissions can have changed since then, and someone can have given its name to another role
  async function checkRoles() {
    const current = await Promise.all(
      roles.added.map(async (marked) => {
        try {
          return { marked, role: await loadRole(marked.id) }
        } catch (error) {
          throw error instanceof ApiError && error.status === 404 ? new ApiError(404, { detail: noLongerExists([marked.name]) }) : error
        }
      }),
    )
    const renamed = current.filter(({ marked, role }) => marked.name !== role.name)
    const changed = current.filter((x) => !renamed.includes(x) && !isSame(x.marked.permissions, x.role.permissions))
    renamed.forEach(({ marked }) => roles.undo(marked.id))
    changed.forEach(({ role }) => roles.add(role))
    if (renamed.length + changed.length === 0) return undefined
    return [
      'Nothing was saved.',
      ...renamed.map(({ marked, role }) => `${quote([marked.name])} is now called ${quote([role.name])}, so it is no longer marked.`),
      ...(changed.length > 0 ? [`The permissions of ${quote(changed.map(({ role }) => role.name))} have changed.`] : []),
      ...(count > renamed.length ? ['Check your changes and save again.'] : []),
    ].join(' ')
  }

  // the list to choose from doesn't have the permissions of a role, and they are needed to show what it gives
  async function addRole(roleId: string, name: string) {
    saving.setOutcome(undefined)
    setRoleError(undefined)
    if (!loadingController.current || loadingController.current.signal.aborted) loadingController.current = new AbortController()
    const { signal } = loadingController.current
    setLoadingRoles((x) => [...x, roleId])
    try {
      const role = await loadRole(roleId, signal)
      if (signal.aborted) return
      roles.add(role)
    } catch (error) {
      if (signal.aborted) return
      if (!(error instanceof ApiError)) throw error
      setRoleError({ error: error.status === 404 ? new ApiError(404, { detail: "It doesn't exist anymore." }) : error, name })
    }
    setLoadingRoles((x) => x.filter((other) => other !== roleId))
  }

  function close(button: HTMLButtonElement | null) {
    setAdding(undefined)
    focusOrHeading(button)
  }

  const onChange = () => saving.setOutcome(undefined)
  const buttonProps = { canRemove: canManage, disabled: isBusy, onChange }
  const hasButtons = canManage || count > 0 // what is marked stays, and can be undone, while the site is read-only

  return (
    <section>
      <Breadcrumb items={[{ label: 'Users', to: `/users${listSearch ?? ''}` }, { label: name, to: `/users/${id}`, state: { listSearch } }]} current="Access" />
      <PageHeading>{`Access of ${name}`}</PageHeading>
      {error && <ErrorMessage error={error} onRetry={reload} />}
      {access && (
        <AccessTables
          access={access}
          roleChanges={{
            above: (
              <>
                {canAdd && adding === 'role' && (
                  <MarkChoice
                    disabled={isBusy}
                    given={[...idsOf([...access.roles, ...roles.added]), ...loadingRoles]}
                    label="Role"
                    search={{ ...roleSearch, count: maxRoles }}
                    onChoose={(roleId, name) => void addRole(roleId, name)}
                    onClose={() => close(addRoleButton.current)}
                  />
                )}
                {roleError && <ErrorMessage error={roleError.error} text={`${quote([roleError.name])} isn't marked.`} />}
                {loadingRoles.length > 0 && <p>Loading...</p>}
              </>
            ),
            button: canAdd && <button ref={addRoleButton} aria-expanded={adding === 'role'} disabled={isBusy} onClick={() => setAdding(adding === 'role' ? undefined : 'role')}>Add role</button>,
            getButton: hasButtons ? (role) => <MarkButton {...buttonProps} item={role} listId="roles" marks={roles} name={`role ${role.name}`} /> : undefined,
            marks: roles,
          }}
          permissionChanges={{
            above: canAdd && adding === 'permission' && (
              <AddPermission
                disabled={isBusy}
                given={[...access.directPermissions, ...idsOf(permissions.added)]}
                onChoose={(permission) => {
                  onChange()
                  permissions.add({ id: permission })
                }}
                onClose={() => close(addPermissionButton.current)}
              />
            ),
            button: canAdd && <button ref={addPermissionButton} aria-expanded={adding === 'permission'} disabled={isBusy} onClick={() => setAdding(adding === 'permission' ? undefined : 'permission')}>Add permission</button>,
            getButton: hasButtons ? (permission) => <MarkButton {...buttonProps} item={permission} listId="permissions" marks={permissions} name={`direct permission ${permission.id}`} /> : undefined,
            marks: permissions,
          }}
        />
      )}
      <ChangesBar
        counts={[...countMarks('role', roles), ...countMarks('direct permission', permissions)]}
        isWaiting={loadingRoles.length > 0}
        note={isOwn && 'This is your own access.'}
        question={question.element}
        saving={saving}
        onUndoAll={clear}
      />
    </section>
  )
}

// a component of its own, so that the permissions to choose from are only loaded when the field is opened
function AddPermission(props: Pick<ComponentProps<typeof MarkChoice>, 'disabled' | 'given' | 'onChoose' | 'onClose'>) {
  return <MarkChoice {...usePermissionChoices()} label="Permission" {...props} />
}
