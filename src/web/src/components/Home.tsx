import { useEffect, useRef, useState } from 'react'
import type { CurrentUser, Person } from '../api'
import { Countries } from './Countries'
import { CreatePerson } from './CreatePerson'
import { MyDetails } from './MyDetails'
import { People } from './People'
import { PersonDetails } from './PersonDetails'
import { Users } from './Users'

export function Home({ user, onPersonSaved }: { user: CurrentUser; onPersonSaved: (person: Person) => void }) {
  const [selectedPersonId, setSelectedPersonId] = useState<string>()
  const [myDetailsLoads, setMyDetailsLoads] = useState(0) // a new key loads "Your details" again
  const peopleHeading = useRef<HTMLHeadingElement>(null)
  const restoreFocus = useRef(false)

  // the button that opened the details is gone; without this the focus would fall back to the page
  useEffect(() => {
    if (!selectedPersonId && restoreFocus.current) {
      restoreFocus.current = false
      peopleHeading.current?.focus()
    }
  }, [selectedPersonId])

  function closeDetails() {
    restoreFocus.current = true
    setSelectedPersonId(undefined)
  }

  return (
    <>
      <section>
        <h1>Hello {user.displayName ?? user.username}</h1>
        <p>Your permissions: {user.permissions.join(', ') || 'none'}</p>
      </section>
      <MyDetails key={myDetailsLoads} onSaved={onPersonSaved} />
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
      {user.permissions.includes('people.read') &&
        (selectedPersonId ? (
          // replaces the list, so the list loads again when it is shown, without its search and page
          <PersonDetails id={selectedPersonId} permissions={user.permissions} onClose={closeDetails} onDeleted={closeDetails}
            onSaved={(person) => {
              // the same person is also shown, and its version used, under "Your details", and its name is in the greeting
              if (selectedPersonId === user.personId) {
                onPersonSaved(person)
                setMyDetailsLoads((count) => count + 1)
              }
            }}
          />
        ) : (
          <section>
            <h2 ref={peopleHeading} tabIndex={-1}>
              People
            </h2>
            {user.permissions.includes('people.create') && <CreatePerson onCreated={setSelectedPersonId} />}
            <People onSelect={setSelectedPersonId} />
          </section>
        ))}
    </>
  )
}
