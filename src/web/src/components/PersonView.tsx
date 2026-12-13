import type { ReactNode } from 'react'
import { Link } from 'react-router'
import type { Person } from '../api'
import { usePageState, type PageState } from '../useFormPage'

interface ContactItem {
  id: string
  value: string
  isPrimary: boolean
  isVerified: boolean
  source: string
}

function ContactItems({ items, providerDescription }: { items: ContactItem[]; providerDescription: string }) {
  if (items.length === 0) return <p>None</p>
  return (
    <ul>
      {items.map((item) => (
        <li key={item.id}>
          {item.value}
          {item.isPrimary && ', primary'}
          {item.isVerified && ', verified'}
          {item.source === 'IdentityProvider' && `, ${providerDescription}`}
        </li>
      ))}
    </ul>
  )
}

// the values of a person and, when shown, their email addresses and phone numbers; a link to a form is only shown when its address is given; children (e.g. a button) are shown in the row of the last link
export function PersonView({
  person,
  providerDescription,
  showContactDetails,
  editPath,
  editContactDetailsPath,
  children,
}: {
  person: Person
  providerDescription: string // why a value can't be changed, e.g. 'from your identity provider'
  showContactDetails: boolean
  editPath?: string
  editContactDetailsPath?: string
  children?: ReactNode
}) {
  const linkState: PageState = { listSearch: usePageState().listSearch, fromParent: true }

  return (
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
      {(editPath || (!showContactDetails && children)) && (
        <div className="actions">
          {editPath && <Link to={editPath} state={linkState} className="button">Edit</Link>}
          {!showContactDetails && children}
        </div>
      )}
      {showContactDetails && (
        <>
          <h2>Email addresses</h2>
          <ContactItems items={(person.emailAddresses ?? []).map((x) => ({ ...x, value: x.address }))} providerDescription={providerDescription} />
          <h2>Phone numbers</h2>
          <ContactItems items={(person.phoneNumbers ?? []).map((x) => ({ ...x, value: x.number }))} providerDescription={providerDescription} />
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
