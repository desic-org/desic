import { useEffect, useRef, useState } from 'react'
import { Link, useLocation, useNavigate, useParams } from 'react-router'
import { addApi, ApiError, deleteApi } from '../api'
import type { PageProps } from '../app/pages'
import { Breadcrumb } from '../shared/Breadcrumb'
import { ErrorMessage } from '../shared/ErrorMessage'
import { focusOrHeading } from '../shared/focusOrHeading'
import { usePageState, type PageState } from '../shared/forms/useFormPage'
import { CreatedAndModified } from '../shared/items/CreatedAndModified'
import { DeletedNote } from '../shared/items/DeletedNote'
import { ItemId } from '../shared/items/ItemId'
import { ItemLink } from '../shared/items/ItemLink'
import { useItem } from '../shared/items/useItem'
import { useQuestion } from '../shared/items/useQuestion'
import { PageHeading } from '../shared/PageHeading'

// one user, with the buttons to change them, each only with its permission; the name links to their person
// also a deleted one for who may see them: without the buttons, because the api refuses every change
export function UserDetails({ user: currentUser, onOwnAccessChanged }: PageProps) {
  const id = useParams().id!
  const location = useLocation()
  const navigate = useNavigate()
  const { listSearch } = usePageState()
  const list = `/users${listSearch ?? ''}` // as it was when the user was chosen
  const can = (permission: string) => currentUser.permissions.includes(permission) // only decides what to show, the api checks them itself
  const { data: user, error, etag, reload } = useItem('/v1/users/{id}', id, can('users.read-deleted'))
  const { ask, asking, element: question } = useQuestion()
  const [enabling, setEnabling] = useState(false)
  const [enableError, setEnableError] = useState<ApiError>()
  const enableButton = useRef<HTMLButtonElement>(null)
  const name = user?.username ?? 'User' // until it is loaded
  const shownName = user?.displayName ?? 'Not set'
  const canSeePerson = !user?.deleted || can('people.read-deleted') // the person is always deleted together with the user

  const linkState = { fromParent: true, listSearch } satisfies PageState
  const isOwn = user?.id === currentUser.id // not the id in the address, which can have capitals
  const warning = isOwn ? " This is you: you can't use this site afterwards." : ''

  // continue at the button, which lost the focus while it was disabled, and is gone when the system became read-only
  useEffect(() => {
    if (enableError && !enabling) focusOrHeading(enableButton.current)
  }, [enableError, enabling])

  async function disable() {
    await addApi('/v1/users/{id}/disabled', { id })
    reload()
    if (isOwn) onOwnAccessChanged()
  }

  async function enable() {
    setEnabling(true)
    setEnableError(undefined)
    try {
      await deleteApi('/v1/users/{id}/disabled', { id })
      reload()
      if (enableButton.current) document.querySelector('h1')?.focus() // the button is about to be replaced by "Disable"; not when another page was opened in the meantime
    } catch (error) {
      if (!(error instanceof ApiError)) throw error
      setEnableError(error)
    }
    setEnabling(false)
  }

  async function remove() {
    await deleteApi('/v1/users/{id}', { id })
    if (isOwn) onOwnAccessChanged()
    // not when another page was opened in the meantime; replace, so that going back doesn't show the deleted user
    if (window.location.pathname === location.pathname) void navigate(list, { replace: true })
  }

  return (
    <section>
      <Breadcrumb items={[{ label: 'Users', to: list }]} current={name} />
      <PageHeading>{name}</PageHeading>
      {error && <ErrorMessage error={error} onRetry={reload} />}
      {user && (
        <>
          <DeletedNote item={user} />
          <dl>
            <dt>Username</dt>
            <dd>{user.username}</dd>
            <dt>Name</dt>
            <dd>{canSeePerson ? <ItemLink type="pers" id={user.personId} withoutLink={shownName}>{user.displayName ?? 'View person'}</ItemLink> : shownName}</dd>
            {!user.deleted && (
              <>
                <dt>Active</dt>
                <dd>{user.isActive ? 'Yes' : 'No'}</dd>
              </>
            )}
            <CreatedAndModified item={user} />
            <ItemId id={user.id} />
          </dl>
          {!user.deleted && (
            <div className="actions">
              {can('users.update') && etag && (
                <Link className="button" to={`/users/${id}/edit`} state={linkState}>
                  Edit
                </Link>
              )}
              {can('users.read-access') && (
                <Link className="button" to={`/users/${id}/access`} state={linkState}>
                  Access
                </Link>
              )}
              {can('users.disable') && !user.isActive && (
                <button ref={enableButton} disabled={enabling} onClick={enable}>
                  Enable
                </button>
              )}
              {can('users.disable') && user.isActive && asking !== 'disable' && (
                <button
                  id="disable"
                  onClick={() => ask({ buttonId: 'disable', confirmLabel: 'Disable', text: `Disable ${name}? They can't use the site until they are enabled again.${warning}`, onConfirm: disable })}
                >
                  Disable
                </button>
              )}
              {can('users.delete') && asking !== 'delete' && (
                <button
                  id="delete"
                  className="danger"
                  onClick={() =>
                    ask({
                      buttonId: 'delete',
                      confirmLabel: 'Delete',
                      text: `Delete ${name}? This can't be undone. Their person and contact details are deleted too, and their login can't register again.${warning}`,
                      onConfirm: remove,
                    })
                  }
                >
                  Delete user
                </button>
              )}
            </div>
          )}
          {enableError && <ErrorMessage error={enableError} />}
          {question}
        </>
      )}
    </section>
  )
}
