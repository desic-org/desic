import { useParams } from 'react-router'
import { getUrl, putApi, type Person, type UpdateContactDetails } from '../api'
import type { PageProps } from '../app/pages'
import { Breadcrumb } from '../shared/Breadcrumb'
import { EditPage } from '../shared/forms/EditPage'
import { usePageState } from '../shared/forms/useFormPage'
import { ContactDetailsForm } from './ContactDetailsForm'
import { PersonForm, type PersonValues } from './PersonForm'
import { personName } from './personName'

// what the two pages below have in common; current is the page itself in the path
function usePersonPage({ user, onPersonSaved }: PageProps, current: string) {
  const id = useParams().id!
  const { listSearch } = usePageState()
  const parent = `/people/${id}`
  return {
    id,
    page: {
      // the greeting shows the name of the signed-in user's own person, and dates use its locale and time zone
      onSaved: (person: Person) => {
        if (person.id === user.personId) onPersonSaved(person)
      },
      parent,
      path: (person?: Person) => (
        <Breadcrumb
          items={[
            { label: 'People', to: `/people${listSearch ?? ''}` },
            { label: person ? personName(person) : 'Person', to: parent, state: { listSearch } },
          ]}
          current={current}
        />
      ),
      url: getUrl('/v1/people/{id}', { path: { id } }),
    },
  }
}

// the form for the values of a person
export function EditPerson(props: PageProps) {
  const { id, page } = usePersonPage(props, 'Edit')
  return (
    <EditPage<Person, PersonValues> {...page} heading="Edit person" save={(body, etag) => putApi('/v1/people/{id}', { id }, body, etag)}>
      {({ item, ...form }) => <PersonForm name="Edit person" noValue="Not set" person={item} providerDescription="From the identity provider" {...form} />}
    </EditPage>
  )
}

// the form for the email addresses and phone numbers of a person
export function EditPersonContactDetails(props: PageProps) {
  const { id, page } = usePersonPage(props, 'Edit contact details')
  return (
    <EditPage<Person, UpdateContactDetails> {...page} heading="Edit contact details" save={(body, etag) => putApi('/v1/people/{id}/contact-details', { id }, body, etag)}>
      {({ item, ...form }) => <ContactDetailsForm name="Edit contact details" person={item} providerDescription="From the identity provider" {...form} />}
    </EditPage>
  )
}
