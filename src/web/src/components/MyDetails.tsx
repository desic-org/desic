import { useRef } from 'react'
import { getUrl, putApi, type Person } from '../api'
import { useApi } from '../useApi'
import { ContactDetailsForm } from './ContactDetailsForm'
import { ErrorMessage } from './ErrorMessage'
import { PageHeading } from './PageHeading'
import { PersonForm } from './PersonForm'
import { PersonView } from './PersonView'
import { useEditing } from './useEditing'

// the signed-in user's own person; onSaved gets the saved person after a change, since the greeting shows a name that comes from the same person
export function MyDetails({ onSaved }: { onSaved: (person: Person) => void }) {
  const { data: person, error, etag, reload, set } = useApi(getUrl('/v1/me/person'))
  const { editing, lastEdited, open, close } = useEditing()
  const heading = useRef<HTMLHeadingElement>(null)

  return (
    <section>
      <PageHeading ref={heading}>Profile</PageHeading>
      {error && <ErrorMessage error={error} onRetry={reload} />}
      {person && !editing && (
        <PersonView
          person={person}
          providerDescription="from your identity provider"
          showContactDetails
          onEdit={etag ? () => open('person') : undefined}
          onEditContactDetails={etag ? () => open('contact') : undefined}
          focusButtonOf={lastEdited}
          focusFallback={heading}
        />
      )}
      {person && editing === 'person' && etag && (
        <PersonForm
          key={etag} // a newer version, e.g. after Reload, opens the form again with its values instead of saving the old ones over them
          name="Edit your details"
          person={person}
          providerDescription="From your identity provider"
          onSave={async (body) => {
            const result = await putApi('/v1/me/person', {}, body, etag)
            set(result.data, result.etag)
            close()
            onSaved(result.data)
          }}
          onCancel={() => close()}
          onReload={() => {
            close()
            reload()
          }}
        />
      )}
      {person && editing === 'contact' && etag && (
        <ContactDetailsForm
          key={etag} // a newer version, e.g. after Reload, opens the form again with its values instead of saving the old ones over them
          person={person}
          providerDescription="From your identity provider"
          onSave={async (body) => {
            const result = await putApi('/v1/me/person/contact-details', {}, body, etag)
            set(result.data, result.etag)
            close()
            onSaved(result.data)
          }}
          onCancel={() => close()}
          onReload={() => {
            close()
            reload()
          }}
        />
      )}
    </section>
  )
}
