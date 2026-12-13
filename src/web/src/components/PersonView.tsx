import { useEffect, useRef, type ReactNode, type RefObject } from 'react'
import type { Person } from '../api'
import type { EditingForm } from './useEditing'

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

// the values of a person and, when shown, their email addresses and phone numbers; a button is only shown when its handler is given; children (e.g. another button) are shown in the row of the last button
export function PersonView({
  person,
  providerDescription,
  showContactDetails,
  onEdit,
  onEditContactDetails,
  focusButtonOf,
  focusFallback,
  children,
}: {
  person: Person
  providerDescription: string // why a value can't be changed, e.g. 'from your identity provider'
  showContactDetails: boolean
  onEdit?: () => void
  onEditContactDetails?: () => void
  focusButtonOf?: EditingForm // the form that was just closed: its button takes the focus when this is shown
  focusFallback?: RefObject<HTMLElement | null> // takes the focus when that button is not there
  children?: ReactNode
}) {
  const editButton = useRef<HTMLButtonElement>(null)
  const contactButton = useRef<HTMLButtonElement>(null)
  useEffect(() => {
    if (!focusButtonOf) return
    const button = focusButtonOf === 'person' ? editButton.current : contactButton.current
    ;(button ?? focusFallback?.current)?.focus()
  }, [focusButtonOf, focusFallback])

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
      {(onEdit || (!showContactDetails && children)) && (
        <div className="actions">
          {onEdit && <button ref={editButton} onClick={onEdit}>Edit</button>}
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
      {showContactDetails && (onEditContactDetails || children) && (
        <div className="actions">
          {onEditContactDetails && <button ref={contactButton} onClick={onEditContactDetails}>Edit contact details</button>}
          {children}
        </div>
      )}
    </>
  )
}
