import { useEffect, useRef, useState } from 'react'
import { useLocation, useNavigate, useParams } from 'react-router'
import { ApiError, deleteApi } from '../api'
import type { PageProps } from '../app/pages'
import { Breadcrumb } from '../shared/Breadcrumb'
import { ErrorMessage } from '../shared/ErrorMessage'
import { usePageState } from '../shared/forms/useFormPage'
import { CreatedAndModified } from '../shared/items/CreatedAndModified'
import { DeletedNote } from '../shared/items/DeletedNote'
import { ItemId } from '../shared/items/ItemId'
import { ItemLink } from '../shared/items/ItemLink'
import { useItem } from '../shared/items/useItem'
import { PageHeading } from '../shared/PageHeading'
import { personName } from './personName'
import { PersonView } from './PersonView'

// one person, with what the permissions allow: links to change the values and the contact details, and a button to delete the person
// also a deleted one for who may see them, without these links and the button: the api refuses every change
export function PersonDetails({ user }: PageProps) {
  const id = useParams().id!
  const location = useLocation()
  const list = `/people${usePageState().listSearch ?? ''}` // as it was when the person was chosen
  const navigate = useNavigate()
  const permissions = user.permissions // only decides what to show, the api checks them itself
  const { data: person, error, etag, reload } = useItem('/v1/people/{id}', id, permissions.includes('people.read-deleted'))
  const [asking, setAsking] = useState(false) // whether the question to delete is shown
  const [deleting, setDeleting] = useState(false)
  const [deleteError, setDeleteError] = useState<ApiError>()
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

  const name = person ? personName(person) : 'Person'
  const canUpdate = permissions.includes('people.update') && etag !== undefined && !person?.deleted // a deleted person has an ETag too
  const canSeeUser = !person?.deleted || permissions.includes('users.read-deleted') // the user is always deleted together with the person
  const hasContactDetails = person?.emailAddresses != null || person?.phoneNumbers != null // the api leaves them out without people.read-contact-details

  return (
    <section>
      <Breadcrumb items={[{ label: 'People', to: list }]} current={name} />
      <PageHeading>{name}</PageHeading>
      {error && <ErrorMessage error={error} onRetry={reload} />}
      {person && (
        <>
          <DeletedNote item={person} />
          <PersonView
            person={person}
            showContactDetails={hasContactDetails}
            editPath={canUpdate ? `/people/${id}/edit` : undefined}
            editContactDetailsPath={canUpdate && hasContactDetails && permissions.includes('people.read-contact-details') ? `/people/${id}/contact-details/edit` : undefined}
            extraValues={
              <>
                <dt>User</dt>
                <dd>{person.userId ? <>Yes {canSeeUser && <ItemLink type="user" id={person.userId} withoutLink={null}>View user</ItemLink>}</> : 'No'}</dd>
                <CreatedAndModified item={person} />
                <ItemId id={person.id} />
              </>
            }
          >
            {permissions.includes('people.delete') && !person.userId && !person.deleted && !asking && (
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
    </section>
  )
}
