import { useState } from 'react'
import { useParams } from 'react-router'
import { getUrl } from '../api'
import type { PageProps } from '../pages'
import { useApi } from '../useApi'
import { usePageState } from '../useFormPage'
import { Breadcrumb } from './Breadcrumb'
import { CreatedAndModified } from './CreatedAndModified'
import { DeletedNote } from './DeletedNote'
import { ErrorMessage } from './ErrorMessage'
import { ItemLink } from './ItemLink'
import { PageHeading } from './PageHeading'

// one user of the list, or a deleted one that something still links to; the name links to their person, unless they are deleted
export function UserDetails({ user: currentUser }: PageProps) {
  const id = useParams().id!
  const list = `/users${usePageState().listSearch ?? ''}` // as it was when the user was chosen
  const [onlyDeleted, setOnlyDeleted] = useState(false)
  const { data: user, error, isCurrent, reload } = useApi(getUrl('/v1/users/{id}', { path: { id }, query: onlyDeleted ? { Deleted: 'Only' } : undefined }))
  // asked separately, and only when there is no such user: the api logs every request for deleted ones, and refuses it without the permission
  if (!onlyDeleted && error?.status === 404 && currentUser.permissions.includes('users.read-deleted')) setOnlyDeleted(true)
  const name = user?.username ?? 'User' // until it is loaded
  const shownName = user?.displayName ?? 'Not set'

  return (
    <section>
      <Breadcrumb items={[{ label: 'Users', to: list }]} current={name} />
      <PageHeading>{name}</PageHeading>
      {error && isCurrent && <ErrorMessage error={error} onRetry={reload} />}
      {user && (
        <>
          <DeletedNote item={user} />
          <dl>
            <dt>Username</dt>
            <dd>{user.username}</dd>
            <dt>Name</dt>
            {/* the person is always deleted together with the user, and the page of a person doesn't show deleted ones */}
            <dd>{user.deleted ? shownName : <ItemLink type="pers" id={user.personId} withoutLink={shownName}>{user.displayName ?? 'View person'}</ItemLink>}</dd>
            {!user.deleted && (
              <>
                <dt>Active</dt>
                <dd>{user.isActive ? 'Yes' : 'No'}</dd>
              </>
            )}
            <CreatedAndModified item={user} />
          </dl>
        </>
      )}
    </section>
  )
}
