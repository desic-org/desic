import { getUrl, putApi, type Person, type UpdateContactDetails } from '../api'
import type { PageProps } from '../app/pages'
import { ContactDetailsForm } from '../people/ContactDetailsForm'
import { PersonForm, type PersonValues } from '../people/PersonForm'
import { Breadcrumb } from '../shared/Breadcrumb'
import { getBrowserTimeZone } from '../shared/forms/choices'
import { EditPage } from '../shared/forms/EditPage'

// what the two pages below have in common; current is the page itself in the path
function getPage({ onPersonSaved }: PageProps, current: string) {
  return {
    onSaved: onPersonSaved, // the greeting shows the name of the same person, and dates use its locale and time zone
    parent: '/profile',
    path: () => <Breadcrumb items={[{ label: 'Profile', to: '/profile' }]} current={current} />,
    url: getUrl('/v1/me/person'),
  }
}

// the form for the values of the signed-in user's own person
export function EditMyDetails(props: PageProps) {
  return (
    <EditPage<Person, PersonValues> {...getPage(props, 'Edit')} heading="Edit your details" save={(body, etag) => putApi('/v1/me/person', {}, body, etag)}>
      {({ item, ...form }) => <PersonForm name="Edit your details" noValue="Same as my browser" person={item} providerDescription="From your identity provider" {...form} />}
    </EditPage>
  )
}

// the form for the email addresses and phone numbers of the signed-in user's own person
export function EditMyContactDetails(props: PageProps) {
  return (
    <EditPage<Person, UpdateContactDetails> {...getPage(props, 'Edit contact details')} heading="Edit your contact details" save={(body, etag) => putApi('/v1/me/person/contact-details', {}, body, etag)}>
      {({ item, ...form }) => <ContactDetailsForm name="Edit your contact details" person={item} providerDescription="From your identity provider" timeZoneIfNotSet={getBrowserTimeZone()} {...form} />}
    </EditPage>
  )
}
