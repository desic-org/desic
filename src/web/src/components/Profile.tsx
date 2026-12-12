import type { PageProps } from '../pages'
import { MyDetails } from './MyDetails'

export function Profile({ user, onPersonSaved }: PageProps) {
  return (
    <>
      <MyDetails onSaved={onPersonSaved} />
      <section>
        <h2>Account</h2>
        <dl>
          <dt>Username</dt>
          <dd>{user.username}</dd>
          <dt>Permissions</dt>
          <dd>{user.permissions.join(', ') || 'None'}</dd>
        </dl>
      </section>
    </>
  )
}
