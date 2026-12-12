import { useState } from 'react'
import { getUrl, putApi } from '../api'
import { useApi } from '../useApi'
import { ErrorMessage } from './ErrorMessage'
import { PersonForm } from './PersonForm'

// the signed-in user's own person
export function MyDetails() {
  const { data: person, error, etag, reload, set } = useApi(getUrl('/v1/me/person'))
  const [editing, setEditing] = useState(false)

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
          {etag && <button onClick={() => setEditing(true)}>Edit</button>}
        </>
      )}
      {person && editing && etag && (
        <PersonForm
          name="Edit your details"
          person={person}
          providerDescription="From your identity provider"
          onSave={async (body) => {
            const result = await putApi('/v1/me/person', {}, body, etag)
            set(result.data, result.etag)
            setEditing(false)
          }}
          onCancel={() => setEditing(false)}
          onReload={() => {
            setEditing(false)
            reload()
          }}
        />
      )}
    </section>
  )
}
