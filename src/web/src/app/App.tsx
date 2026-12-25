import { useMemo } from 'react'
import { Link } from 'react-router'
import { getUrl, problemTypes } from '../api'
import { createDateFormats, DateFormats } from '../shared/dates/dateFormats'
import { ErrorMessage } from '../shared/ErrorMessage'
import { PreferencesProvider } from '../shared/preferences/PreferencesProvider'
import { useApi } from '../shared/useApi'
import { ErrorBoundary } from './ErrorBoundary'
import { Layout } from './Layout'
import { Register } from './Register'
import { SignIn } from './SignIn'

function App() {
  const { data: user, error, reload, set } = useApi(getUrl('/v1/me'))
  const dateFormats = useMemo(() => createDateFormats({ locale: user?.locale, timeZone: user?.timeZone }), [user?.locale, user?.timeZone])
  const signedIn = user !== undefined || (error !== undefined && error.status !== 401)

  let content = <p>Loading...</p>
  if (user) {
    // the key: loading the same user again doesn't replace what they chose in the meantime
    content = (
      <PreferencesProvider key={user.id} saved={user.preferences}>
        <Layout user={user} onOwnAccessChanged={reload} onPersonSaved={(person) => set({ ...user, displayName: person.displayName, locale: person.locale, timeZone: person.timeZone })} />
      </PreferencesProvider>
    )
  } else if (error?.status === 401) content = <SignIn />
  else if (error?.type === problemTypes.userNotRegistered) content = <Register onRegistered={reload} />
  else if (error) content = <ErrorMessage error={error} />

  return (
    <>
      <header>
        <Link to="/" className="brand">Desic</Link>
        {user && <Link to="/profile">Profile</Link>}
        {signedIn && (
          // a form, not fetch, because signing out continues at the identity provider
          <form method="post" action="/bff/logout">
            <button>Sign out</button>
          </form>
        )}
      </header>
      <main>
        <DateFormats value={dateFormats}>
          <ErrorBoundary>{content}</ErrorBoundary>
        </DateFormats>
      </main>
    </>
  )
}

export default App
