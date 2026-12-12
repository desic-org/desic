import { PageHeading } from './PageHeading'

export function SignIn() {
  const failed = new URLSearchParams(window.location.search).get('signin') === 'failed' // set by the bff
  return (
    <section>
      <PageHeading>Welcome</PageHeading>
      {failed && <p role="alert" className="error">Signing in did not work. Please try again.</p>}
      <p>Sign in to continue.</p>
      {/* a link, not fetch, because signing in continues at the identity provider */}
      <a className="button" href="/bff/login">Sign in</a>
    </section>
  )
}
