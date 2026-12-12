import { useState } from 'react'
import type { CurrentUser } from '../api'
import { Countries } from './Countries'
import { CreatePerson } from './CreatePerson'
import { MyDetails } from './MyDetails'
import { People } from './People'
import { Users } from './Users'

export function Home({ user }: { user: CurrentUser }) {
  const [, setSelectedPersonId] = useState<string>() // shown as details of the person once there are any
  const [peopleLoadCount, setPeopleLoadCount] = useState(0) // a new key loads the list of people again, e.g. after adding one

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
      {user.permissions.includes('people.read') && (
        <section>
          <h2>People</h2>
          {user.permissions.includes('people.create') && (
            <CreatePerson
              onCreated={(id) => {
                setSelectedPersonId(id)
                setPeopleLoadCount((count) => count + 1)
              }}
            />
          )}
          <People key={peopleLoadCount} onSelect={setSelectedPersonId} />
        </section>
      )}
    </>
  )
}
