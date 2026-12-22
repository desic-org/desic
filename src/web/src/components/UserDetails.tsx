import { useParams } from 'react-router'
import { getUrl } from '../api'
import { useApi } from '../useApi'
import { usePageState } from '../useFormPage'
import { Breadcrumb } from './Breadcrumb'
import { CreatedAndModified } from './CreatedAndModified'
import { ErrorMessage } from './ErrorMessage'
import { ItemLink } from './ItemLink'
import { PageHeading } from './PageHeading'

// one user of the list; their name links to their person
export function UserDetails() {
  const id = useParams().id!
  const list = `/users${usePageState().listSearch ?? ''}` // as it was when the user was chosen
  const { data: user, error, reload } = useApi(getUrl('/v1/users/{id}', { path: { id } }))
  const name = user?.username ?? 'User' // until it is loaded

  return (
    <section>
      <Breadcrumb items={[{ label: 'Users', to: list }]} current={name} />
      <PageHeading>{name}</PageHeading>
      {error && <ErrorMessage error={error} onRetry={reload} />}
      {user && (
        <dl>
          <dt>Username</dt>
          <dd>{user.username}</dd>
          <dt>Name</dt>
          <dd>
            <ItemLink type="pers" id={user.personId} withoutLink={user.displayName ?? 'Not set'}>{user.displayName ?? 'View person'}</ItemLink>
          </dd>
          <dt>Active</dt>
          <dd>{user.isActive ? 'Yes' : 'No'}</dd>
          <CreatedAndModified item={user} />
        </dl>
      )}
    </section>
  )
}
