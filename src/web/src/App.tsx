import { getUrl, problemTypes } from './api'
import { ErrorBoundary } from './components/ErrorBoundary'
import { ErrorMessage } from './components/ErrorMessage'
import { Home } from './components/Home'
import { Register } from './components/Register'
import { SignIn } from './components/SignIn'
import { useApi } from './useApi'

function App() {
  const { data: user, error, reload, set } = useApi(getUrl('/v1/me'))
  const signedIn = user !== undefined || (error !== undefined && error.status !== 401)

  let content = <p>Loading...</p>
  if (user) content = <Home user={user} onPersonSaved={(person) => set({ ...user, displayName: person.displayName })} />
  else if (error?.status === 401) content = <SignIn />
  else if (error?.type === problemTypes.userNotRegistered) content = <Register onRegistered={reload} />
  else if (error) content = <ErrorMessage error={error} />

  return (
    <>
      <header>
        <strong>Desic</strong>
        {signedIn && (
          // a form, not fetch, because signing out continues at the identity provider
          <form method="post" action="/bff/logout">
            <button>Sign out</button>
          </form>
        )}
      </header>
      <main>
        <ErrorBoundary>{content}</ErrorBoundary>
      </main>
    </>
  )
}

export default App
