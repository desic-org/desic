import { useRef, useState, type ComponentProps } from 'react'
import { useParams } from 'react-router'
import { addApi, deleteApi, getUrl } from '../api'
import type { PageProps } from '../app/pages'
import { roleSearch } from '../roles/roleSearch'
import { usePermissionChoices } from '../roles/usePermissionChoices'
import { Breadcrumb } from '../shared/Breadcrumb'
import { ErrorMessage } from '../shared/ErrorMessage'
import { focusOrHeading } from '../shared/focusOrHeading'
import { AddChoice } from '../shared/forms/AddChoice'
import { usePageState } from '../shared/forms/useFormPage'
import { RemoveButton } from '../shared/items/RemoveButton'
import { useQuestion } from '../shared/items/useQuestion'
import { PageHeading } from '../shared/PageHeading'
import { useSystemMode } from '../shared/systemMode'
import { useApi } from '../shared/useApi'
import { AccessTables } from './AccessTables'

const maxRoles = 100 // the api returns no more at once

// what a user can do and why; only who may manage access can change it here, and each change is saved right away
export function UserAccess({ user: currentUser, onOwnAccessChanged }: PageProps) {
  const id = useParams().id!
  const { listSearch } = usePageState()
  const { data: access, error, reload } = useApi(getUrl('/v1/users/{id}/access', { path: { id } }))
  const { ask, asking, element: question } = useQuestion() // one for the whole page, shown above the table that it is about
  const [adding, setAdding] = useState<'permission' | 'role'>() // the form that is open
  const keepsForm = useSystemMode() === 'ReadOnly' // a form that is open then stays, although the user can no longer open it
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
                {(canAdd || keepsForm) && adding === 'role' && (
                  <AddChoice
                    given={access.roles.map((role) => role.id)}
                    label="Role"
                    search={{ ...roleSearch, count: maxRoles }}
                    saving={saving}
                    setSaving={setSaving}
                    onAdd={async (roleId) => {
                      await addApi('/v1/users/{id}/roles/{roleId}', { id, roleId })
                      onChanged()
                    }}
                    onClose={() => {
                      setAdding(undefined)
                      focusOrHeading(addRoleButton.current)
                    }}
                  />
                )}
                {isAskingAboutRole && question}
              </>
            ),
            button: canAdd && <button ref={addRoleButton} aria-expanded={adding === 'role'} disabled={saving} onClick={() => setAdding(adding === 'role' ? undefined : 'role')}>Add role</button>,
            column: canManage
              ? {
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
              : undefined,
          }}
          permissionChanges={{
            above: (
              <>
                {(canAdd || keepsForm) && adding === 'permission' && (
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
                      focusOrHeading(addPermissionButton.current)
                    }}
                  />
                )}
                {!isAskingAboutRole && question}
              </>
            ),
            button: canAdd && <button ref={addPermissionButton} aria-expanded={adding === 'permission'} disabled={saving} onClick={() => setAdding(adding === 'permission' ? undefined : 'permission')}>Add permission</button>,
            column: canManage
              ? {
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
              : undefined,
          }}
        />
      )}
    </section>
  )
}

// a component of its own, so that the permissions to choose from are only loaded when the form is opened
function AddPermission(props: Pick<ComponentProps<typeof AddChoice>, 'given' | 'onAdd' | 'onClose' | 'saving' | 'setSaving'>) {
  return <AddChoice {...usePermissionChoices()} label="Permission" {...props} />
}
