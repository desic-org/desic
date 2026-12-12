import { useRef } from 'react'
import { getUrl, putApi } from '../api'
import { useApi } from '../useApi'
import { ContactDetailsForm } from './ContactDetailsForm'
import { ErrorMessage } from './ErrorMessage'
import { PersonForm } from './PersonForm'
import { PersonView } from './PersonView'
import { useEditing } from './useEditing'

// the signed-in user's own person
export function MyDetails() {
  const { data: person, error, etag, reload, set } = useApi(getUrl('/v1/me/person'))
  const { editing, lastEdited, open, close } = useEditing()
  const heading = useRef<HTMLHeadingElement>(null)

  return (
    <section>
      <h2 ref={heading} tabIndex={-1}>
        Your details
      </h2>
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
          name="Edit your details"
          person={person}
          providerDescription="From your identity provider"
          onSave={async (body) => {
            const result = await putApi('/v1/me/person', {}, body, etag)
            set(result.data, result.etag)
            close()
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
          person={person}
          providerDescription="From your identity provider"
          onSave={async (body) => {
            const result = await putApi('/v1/me/person/contact-details', {}, body, etag)
            set(result.data, result.etag)
            close()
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
