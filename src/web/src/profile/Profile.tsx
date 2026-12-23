import type { PageProps } from '../app/pages'
import { MyDetails } from './MyDetails'

export function Profile({ user }: PageProps) {
  return (
    <>
      <MyDetails />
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
