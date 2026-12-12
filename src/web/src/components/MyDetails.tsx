import { useState } from 'react'
import { getUrl, putApi } from '../api'
import { useApi } from '../useApi'
import { ContactDetailsForm } from './ContactDetailsForm'
import { ErrorMessage } from './ErrorMessage'
import { PersonForm } from './PersonForm'

interface ContactItem {
  id: string
  value: string
  isPrimary: boolean
  isVerified: boolean
  source: string
}

function ContactItems({ items }: { items: ContactItem[] }) {
  if (items.length === 0) return <p>None</p>
  return (
    <ul>
      {items.map((item) => (
        <li key={item.id}>
          {item.value}
          {item.isPrimary && ', primary'}
          {item.isVerified && ', verified'}
          {item.source === 'IdentityProvider' && ', from your identity provider'}
        </li>
      ))}
    </ul>
  )
}

// the signed-in user's own person
export function MyDetails() {
  const { data: person, error, etag, reload, set } = useApi(getUrl('/v1/me/person'))
  const [editing, setEditing] = useState<'person' | 'contact'>()

  return (
    <section>
      <h2>Your details</h2>
      {error && <ErrorMessage error={error} onRetry={reload} />}
      {person && !editing && (
        <>
          <dl>
            <dt>Display name</dt>
            <dd>{person.displayName ?? 'Not set'}</dd>
            <dt>Given name</dt>
            <dd>{person.givenName ?? 'Not set'}</dd>
            <dt>Family name</dt>
            <dd>{person.familyName ?? 'Not set'}</dd>
            <dt>Locale</dt>
            <dd>{person.locale ?? 'Not set'}</dd>
            <dt>Time zone</dt>
            <dd>{person.timeZone ?? 'Not set'}</dd>
          </dl>
          {etag && <button onClick={() => setEditing('person')}>Edit</button>}
          <h3>Email addresses</h3>
          <ContactItems items={(person.emailAddresses ?? []).map((x) => ({ ...x, value: x.address }))} />
          <h3>Phone numbers</h3>
          <ContactItems items={(person.phoneNumbers ?? []).map((x) => ({ ...x, value: x.number }))} />
          {etag && <button onClick={() => setEditing('contact')}>Edit contact details</button>}
        </>
      )}
      {person && editing === 'person' && etag && (
        <PersonForm
          name="Edit your details"
          person={person}
          providerDescription="From your identity provider"
          onSave={async (body) => {
            const result = await putApi('/v1/me/person', {}, body, etag)
            set(result.data, result.etag)
            setEditing(undefined)
          }}
          onCancel={() => setEditing(undefined)}
          onReload={() => {
            setEditing(undefined)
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
            setEditing(undefined)
          }}
          onCancel={() => setEditing(undefined)}
          onReload={() => {
            setEditing(undefined)
            reload()
          }}
        />
      )}
    </section>
  )
}
