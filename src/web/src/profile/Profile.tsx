import { Link } from 'react-router'
import { getUrl } from '../api'
import type { PageProps } from '../app/pages'
import { PersonView } from '../people/PersonView'
import { ErrorMessage } from '../shared/ErrorMessage'
import { PageHeading } from '../shared/PageHeading'
import { useApi } from '../shared/useApi'

// the signed-in user's own person, with their username and links to their access and preferences, which are also there when the person can't be loaded
export function Profile({ user }: PageProps) {
  const { data: person, error, etag, reload } = useApi(getUrl('/v1/me/person'))
  const username = (
    <>
      <dt>Username</dt>
      <dd>{user.username}</dd>
    </>
  )
  const links = (
    <>
      <Link className="button" to="/profile/access">Access</Link>
      <Link className="button" to="/profile/preferences">Preferences</Link>
    </>
  )

  return (
    <section>
      <PageHeading>Profile</PageHeading>
      {error && (
        <>
          <ErrorMessage error={error} onRetry={reload} />
          <dl>{username}</dl>
          <div className="actions">{links}</div>
        </>
      )}
      {person && (
        <PersonView
          person={person}
          showContactDetails
          editPath={etag && '/profile/edit'}
          editContactDetailsPath={etag && '/profile/contact-details/edit'}
          firstValues={username}
          links={links}
        />
      )}
    </section>
  )
}
