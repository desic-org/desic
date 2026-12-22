import { useParams } from 'react-router'
import type { PageProps } from '../pages'
import { usePageState } from '../useFormPage'
import { useItem } from '../useItem'
import { Breadcrumb } from './Breadcrumb'
import { CreatedAndModified } from './CreatedAndModified'
import { DeletedNote } from './DeletedNote'
import { ErrorMessage } from './ErrorMessage'
import { ItemLink } from './ItemLink'
import { PageHeading } from './PageHeading'

// one user, also a deleted one for who may see them; the name links to their person
export function UserDetails({ user: currentUser }: PageProps) {
  const id = useParams().id!
  const list = `/users${usePageState().listSearch ?? ''}` // as it was when the user was chosen
  const { data: user, error, reload } = useItem('/v1/users/{id}', id, currentUser.permissions.includes('users.read-deleted'))
  const name = user?.username ?? 'User' // until it is loaded
  const shownName = user?.displayName ?? 'Not set'
  const canSeePerson = !user?.deleted || currentUser.permissions.includes('people.read-deleted') // the person is always deleted together with the user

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
          </dl>
        </>
      )}
    </section>
  )
}
