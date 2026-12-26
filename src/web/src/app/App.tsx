import { useLayoutEffect, useMemo, useRef } from 'react'
import { Link, useMatch } from 'react-router'
import { getUrl, problemTypes } from '../api'
import { createDateFormats, DateFormats } from '../shared/dates/dateFormats'
import { ErrorMessage } from '../shared/ErrorMessage'
import { PreferencesProvider } from '../shared/preferences/PreferencesProvider'
import { LoadedSystemStatus, useSystemMode, useSystemStatus } from '../shared/systemMode'
import { useApi } from '../shared/useApi'
import { Down } from './Down'
import { ErrorBoundary } from './ErrorBoundary'
import { Layout } from './Layout'
import { ReadOnlyBanner } from './ReadOnlyBanner'
import { Register } from './Register'
import { SignIn } from './SignIn'

function App() {
  const { data: user, error, reload, set } = useApi(getUrl('/v1/me'))
  const dateFormats = useMemo(() => createDateFormats({ locale: user?.locale, timeZone: user?.timeZone }), [user?.locale, user?.timeZone])
  const mode = useSystemMode()
  const isDown = mode === 'Down'
  const isReadOnly = mode === 'ReadOnly'
  const isSystemPage = useMatch('/system') !== null && user?.permissions.includes('system.manage-mode')
  const systemStatus = useSystemStatus(isDown || (user !== undefined && (isReadOnly || isSystemPage === true)))
  const signedIn = user !== undefined || (error !== undefined && error.status !== 401)
  const isNew = error?.type === problemTypes.userNotRegistered
  const wasDown = useRef(false)

  // after it was down the title and the focus go to the page, which can still have to be loaded; not the focus when the user has moved on to something else
  useLayoutEffect(() => {
    if (isDown) wasDown.current = true
    const heading = document.querySelector('h1')
    if (isDown || !wasDown.current || !heading) return
    wasDown.current = false
    document.title = `${heading.textContent} - Desic`
    if (document.activeElement === document.body) heading.focus()
  })

  let content = <p>Loading...</p>
  if (user) {
    // the key: loading the same user again doesn't replace what they chose in the meantime
    content = (
      <PreferencesProvider key={user.id} saved={user.preferences}>
        <Layout user={user} onOwnAccessChanged={reload} onPersonSaved={(person) => set({ ...user, displayName: person.displayName, locale: person.locale, timeZone: person.timeZone })} />
      </PreferencesProvider>
    )
  } else if (error?.status === 401) content = <SignIn />
  else if (isNew) content = <Register onRegistered={reload} />
  else if (error) content = <ErrorMessage error={error} onRetry={error.type === problemTypes.down ? reload : undefined} />

  return (
    <>
      <header>
        {/* no links while it is down: they would open another page behind the one for down, and what was typed would be lost */}
        {isDown ? <span className="brand">Desic</span> : <Link to="/" className="brand">Desic</Link>}
        {user && !isDown && <Link to="/profile">Profile</Link>}
        {signedIn && (
          // a form, not fetch, because signing out continues at the identity provider
          <form method="post" action="/bff/logout">
            <button>Sign out</button>
          </form>
        )}
      </header>
      <main>
        <DateFormats value={dateFormats}>
          <LoadedSystemStatus value={systemStatus}>
            {user && isReadOnly && <ReadOnlyBanner />}
            {isDown && <Down hasPage={user !== undefined || isNew} />}
            {/* the page that was open stays, with what was typed */}
            <div className="app" hidden={isDown}>
              <ErrorBoundary>{content}</ErrorBoundary>
            </div>
          </LoadedSystemStatus>
        </DateFormats>
      </main>
    </>
  )
}

export default App
