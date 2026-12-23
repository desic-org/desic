import { useLocation } from 'react-router'
import { loginUrl } from '../shared/loginUrl'
import { PageHeading } from '../shared/PageHeading'

export function SignIn() {
  const location = useLocation()
  const failed = new URLSearchParams(location.search).get('signin') === 'failed' // set by the bff
  return (
    <section>
      <PageHeading>Welcome</PageHeading>
      {failed && <p role="alert" className="error">Signing in did not work. Please try again.</p>}
      <p>Sign in to continue.</p>
      {/* a link, not fetch, because signing in continues at the identity provider */}
      <a className="button primary" href={loginUrl(location)}>Sign in</a>
    </section>
  )
}
