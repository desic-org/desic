import { useEffect, useRef, useState } from 'react'
import { Link, useLocation, useNavigate, useParams } from 'react-router'
import { ApiError, deleteApi, getUrl, putApi, type Person } from '../api'
import type { PageProps } from '../pages'
import { useApi } from '../useApi'
import { ContactDetailsForm } from './ContactDetailsForm'
import { ErrorMessage } from './ErrorMessage'
import { PageHeading } from './PageHeading'
import { PersonForm } from './PersonForm'
import { personName } from './personName'
import { PersonView } from './PersonView'
import { useEditing } from './useEditing'

// given by the link in the list, missing e.g. after opening the address itself
export type PersonLinkState = { listSearch: string } | null

// one person of the list, with what the permissions allow: change the values, the contact details, or delete the person
export function PersonDetails({ user, onPersonSaved }: PageProps) {
  const id = useParams().id!
  const location = useLocation()
  const list = `/people${(location.state as PersonLinkState)?.listSearch ?? ''}` // as it was when the person was chosen
  const navigate = useNavigate()
  const permissions = user.permissions // only decides what to show, the api checks them itself
  const { data: person, error, etag, reload, set } = useApi(getUrl('/v1/people/{id}', { path: { id } }))
  const { editing, lastEdited, open, close } = useEditing()
  const [asking, setAsking] = useState(false) // whether the question to delete is shown
  const [deleting, setDeleting] = useState(false)
  const [deleteError, setDeleteError] = useState<ApiError>()
  const heading = useRef<HTMLHeadingElement>(null)
  const question = useRef<HTMLParagraphElement>(null)
  const deleteButton = useRef<HTMLButtonElement>(null)
  const confirmButton = useRef<HTMLButtonElement>(null)
  const restoreDeleteFocus = useRef(false)

  // the focus would fall back to the page when the button that had it is replaced or disabled
  useEffect(() => {
    if (asking) question.current?.focus()
    else if (restoreDeleteFocus.current) {
      restoreDeleteFocus.current = false
      deleteButton.current?.focus()
    }
  }, [asking])
  useEffect(() => {
    if (deleteError && !deleting) confirmButton.current?.focus()
  }, [deleteError, deleting])

  async function remove() {
    setDeleting(true)
    setDeleteError(undefined)
    try {
      await deleteApi('/v1/people/{id}', { id })
    } catch (error) {
      if (!(error instanceof ApiError)) throw error
      setDeleteError(error)
      setDeleting(false)
      return
    }
    // not when another page was opened in the meantime; replace, so that going back doesn't show the deleted person
    if (window.location.pathname === location.pathname) void navigate(list, { replace: true })
  }

  function cancelDelete() {
    restoreDeleteFocus.current = true
    setDeleteError(undefined)
    setAsking(false)
  }

  // the name is also in the greeting, which comes from the signed-in user's own person
  function onSaved(person: Person) {
    if (person.id === user.personId) onPersonSaved(person)
  }

  const name = person ? personName(person) : 'Person'
  const canUpdate = permissions.includes('people.update') && etag !== undefined
  const hasContactDetails = person?.emailAddresses != null || person?.phoneNumbers != null // the api leaves them out without people.read-contact-details
  const reloadAfterConflict = () => {
    close()
    reload()
  }

  return (
    <section>
      <PageHeading ref={heading}>{name}</PageHeading>
      <Link to={list}>Back to the list</Link>
      {error && <ErrorMessage error={error} onRetry={reload} />}
      {person && !editing && (
        <>
          <PersonView
            person={person}
            providerDescription="from the identity provider"
            showContactDetails={hasContactDetails}
            onEdit={canUpdate ? () => open('person') : undefined}
            onEditContactDetails={canUpdate && hasContactDetails && permissions.includes('people.read-contact-details') ? () => open('contact') : undefined}
            focusButtonOf={lastEdited}
            focusFallback={heading}
          >
            {permissions.includes('people.delete') && !person.userId && !asking && (
              <button className="danger" ref={deleteButton} onClick={() => setAsking(true)}>
                Delete person
              </button>
            )}
          </PersonView>
          {asking && (
            <div>
              <p ref={question} tabIndex={-1}>
                Delete {name}?
              </p>
              <div className="actions">
                <button className="danger" ref={confirmButton} disabled={deleting} onClick={remove}>
                  Delete
                </button>
                <button disabled={deleting} onClick={cancelDelete}>
                  Cancel
                </button>
              </div>
              {deleteError && <ErrorMessage error={deleteError} />}
            </div>
          )}
        </>
      )}
      {person && editing === 'person' && etag && (
        <PersonForm
          key={etag} // a newer version, e.g. after Reload, opens the form again with its values instead of saving the old ones over them
          name="Edit person"
          person={person}
          providerDescription="From the identity provider"
          onSave={async (body) => {
            const result = await putApi('/v1/people/{id}', { id }, body, etag)
            set(result.data, result.etag)
            close()
            onSaved(result.data)
          }}
          onCancel={() => close()}
          onReload={reloadAfterConflict}
        />
      )}
      {person && editing === 'contact' && etag && (
        <ContactDetailsForm
          key={etag} // a newer version, e.g. after Reload, opens the form again with its values instead of saving the old ones over them
          person={person}
          providerDescription="From the identity provider"
          onSave={async (body) => {
            const result = await putApi('/v1/people/{id}/contact-details', { id }, body, etag)
            set(result.data, result.etag)
            close()
            onSaved(result.data)
          }}
          onCancel={() => close()}
          onReload={reloadAfterConflict}
        />
      )}
    </section>
  )
}
