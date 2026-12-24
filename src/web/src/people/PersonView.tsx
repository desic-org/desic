import { useId, type ReactNode } from 'react'
import { Link } from 'react-router'
import type { Person } from '../api'
import { CopyButton } from '../shared/CopyButton'
import { localeName, timeZoneName } from '../shared/forms/choices'
import { formatPhoneNumber } from '../shared/forms/phoneNumbers'
import { usePageState, type PageState } from '../shared/forms/useFormPage'
import { Table, type Column } from '../shared/lists/Table'

interface ContactItem {
  id: string
  value: string
  isPrimary: boolean
  isVerified: boolean
  source: string
}

// the email addresses or the phone numbers; valueLabel is the header of the column with the address or number
function ContactItems({ heading, items, valueLabel }: { heading: string; items: ContactItem[]; valueLabel: string }) {
  const headingId = useId()
  const columns: Column<ContactItem>[] = [
    { label: valueLabel, value: (item) => <>{item.value} <CopyButton value={item.value} /></> },
    { label: 'Primary', value: (item) => (item.isPrimary ? 'Yes' : 'No') },
    { label: 'Verified', value: (item) => (item.isVerified ? 'Yes' : 'No') },
    { label: 'Source', value: (item) => (item.source === 'IdentityProvider' ? 'Identity provider' : 'Entered here') },
  ]
  return (
    <>
      <h2 id={headingId}>{heading}</h2>
      {items.length === 0 ? <p>None</p> : <Table cards columns={columns} items={items} labelledBy={headingId} />}
    </>
  )
}

// the values of a person and, when shown, their email addresses and phone numbers; a link to a form is only shown when its address is given; links are shown next to "Edit", and children (e.g. a button) in the row of the last link
export function PersonView({
  person,
  showContactDetails,
  editPath,
  editContactDetailsPath,
  children,
  extraValues,
  firstValues,
  links,
}: {
  person: Person
  showContactDetails: boolean
  editPath?: string
  editContactDetailsPath?: string
  children?: ReactNode
  extraValues?: ReactNode // below the values of the person, as <dt> and <dd>
  firstValues?: ReactNode // the same, above them
  links?: ReactNode
}) {
  const linkState: PageState = { listSearch: usePageState().listSearch, fromParent: true }

  return (
    <>
      <dl>
        {firstValues}
        <dt>Display name</dt>
        <dd>{person.displayName ?? 'Not set'}</dd>
        <dt>Given name</dt>
        <dd>{person.givenName ?? 'Not set'}</dd>
        <dt>Family name</dt>
        <dd>{person.familyName ?? 'Not set'}</dd>
        <dt>Locale</dt>
        <dd>{person.locale ? localeName(person.locale) : 'Not set'}</dd>
        <dt>Time zone</dt>
        <dd>{person.timeZone ? timeZoneName(person.timeZone) : 'Not set'}</dd>
        {extraValues}
      </dl>
      {(editPath || links || (!showContactDetails && children)) && (
        <div className="actions">
          {editPath && <Link to={editPath} state={linkState} className="button">Edit</Link>}
          {links}
          {!showContactDetails && children}
        </div>
      )}
      {showContactDetails && (
        <>
          <ContactItems heading="Email addresses" valueLabel="Email address" items={(person.emailAddresses ?? []).map((x) => ({ ...x, value: x.address }))} />
          <ContactItems heading="Phone numbers" valueLabel="Phone number" items={(person.phoneNumbers ?? []).map((x) => ({ ...x, value: formatPhoneNumber(x.number) }))} />
        </>
      )}
      {showContactDetails && (editContactDetailsPath || children) && (
        <div className="actions">
          {editContactDetailsPath && <Link to={editContactDetailsPath} state={linkState} className="button">Edit contact details</Link>}
          {children}
        </div>
      )}
    </>
  )
}
