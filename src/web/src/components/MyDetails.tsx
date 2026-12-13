import { getUrl } from '../api'
import { useApi } from '../useApi'
import { ErrorMessage } from './ErrorMessage'
import { PageHeading } from './PageHeading'
import { PersonView } from './PersonView'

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
          providerDescription="from your identity provider"
          showContactDetails
          editPath={etag && '/profile/edit'}
          editContactDetailsPath={etag && '/profile/contact-details/edit'}
        />
      )}
    </section>
  )
}
