import { useLocation, useNavigate, useParams } from 'react-router'
import { deleteApi } from '../api'
import type { PageProps } from '../app/pages'
import { Breadcrumb } from '../shared/Breadcrumb'
import { ErrorMessage } from '../shared/ErrorMessage'
import { usePageState } from '../shared/forms/useFormPage'
import { CreatedAndModified } from '../shared/items/CreatedAndModified'
import { DeletedNote } from '../shared/items/DeletedNote'
import { ItemId } from '../shared/items/ItemId'
import { ItemLink } from '../shared/items/ItemLink'
import { useItem } from '../shared/items/useItem'
import { useQuestion } from '../shared/items/useQuestion'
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
  const { ask, asking, element: question } = useQuestion()

  async function remove() {
    await deleteApi('/v1/people/{id}', { id })
    // not when another page was opened in the meantime; replace, so that going back doesn't show the deleted person
    if (window.location.pathname === location.pathname) void navigate(list, { replace: true })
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
            {permissions.includes('people.delete') && !person.userId && !person.deleted && asking !== 'delete' && (
              <button id="delete" className="danger" onClick={() => ask({ buttonId: 'delete', confirmLabel: 'Delete', text: `Delete ${name}?`, onConfirm: remove })}>
                Delete person
              </button>
            )}
          </PersonView>
          {question}
        </>
      )}
    </section>
  )
}
