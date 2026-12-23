import { getUrl } from '../api'
import { PersonView } from '../people/PersonView'
import { ErrorMessage } from '../shared/ErrorMessage'
import { PageHeading } from '../shared/PageHeading'
import { useApi } from '../shared/useApi'

// the signed-in user's own person
export function MyDetails() {
  const { data: person, error, etag, reload } = useApi(getUrl('/v1/me/person'))

  return (
    <section>
      <PageHeading>Profile</PageHeading>
      {error && <ErrorMessage error={error} onRetry={reload} />}
      {person && (
        <PersonView
          person={person}
          showContactDetails
          editPath={etag && '/profile/edit'}
          editContactDetailsPath={etag && '/profile/contact-details/edit'}
        />
      )}
    </section>
  )
}
