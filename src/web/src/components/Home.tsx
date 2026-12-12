import type { CurrentUser } from '../api'
import { Countries } from './Countries'
import { MyDetails } from './MyDetails'
import { Users } from './Users'

export function Home({ user }: { user: CurrentUser }) {
  return (
    <>
      <section>
        <h1>Hello {user.displayName ?? user.username}</h1>
        <p>Your permissions: {user.permissions.join(', ') || 'none'}</p>
      </section>
      <MyDetails />
      <section>
        <h2>Countries</h2>
        {/* only decides what to show, the api checks the permission itself */}
        {user.permissions.includes('countries.read') ? <Countries /> : <p>You need the permission countries.read to see these. Ask an administrator.</p>}
      </section>
      {user.permissions.includes('users.read') && (
        <section>
          <h2>Users</h2>
          <Users />
        </section>
      )}
    </>
  )
}
