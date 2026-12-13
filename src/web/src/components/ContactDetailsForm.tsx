import { useEffect, useId, useRef, useState, type SubmitEvent } from 'react'
import { ApiError, type Person, type UpdateContactDetails } from '../api'
import { ErrorMessage } from './ErrorMessage'
import { RequiredNote } from './RequiredNote'
import { TextField } from './TextField'

const maxRows = 10

// never reused, so that the errors of a removed row can't end up at a new one
let lastKey = 0
const nextKey = () => ++lastKey

// a row has its own key, so that what is typed and the errors stay with it when other rows are added or removed
interface Row {
  key: number
  value: string
  isPrimary: boolean
  fromProvider: boolean
}

interface Kind {
  property: 'EmailAddresses' | 'PhoneNumbers'
  valueProperty: 'Address' | 'Number'
  legend: string
  fieldLabel: string // followed by the number of the row
  addLabel: string
  removeLabel: string // followed by the number of the row
  primaryLabel: string // followed by the number of the row
}

const emailKind: Kind = { property: 'EmailAddresses', valueProperty: 'Address', legend: 'Email addresses', fieldLabel: 'Email address', addLabel: 'Add email address', removeLabel: 'Remove email address', primaryLabel: 'Primary email address' }
const phoneKind: Kind = { property: 'PhoneNumbers', valueProperty: 'Number', legend: 'Phone numbers', fieldLabel: 'Phone number', addLabel: 'Add phone number', removeLabel: 'Remove phone number', primaryLabel: 'Primary phone number' }

type Errors = { rows: Record<number, string>; list?: string }

const hasFieldErrors = (errors: Errors) => errors.list !== undefined || Object.keys(errors.rows).length > 0

// the api requires exactly one primary row in a list that isn't empty
function withOnePrimary(rows: Row[]): Row[] {
  if (rows.length === 0 || rows.filter((row) => row.isPrimary).length === 1) return rows
  const primary = rows.find((row) => row.isPrimary) ?? rows[0]
  return rows.map((row) => ({ ...row, isPrimary: row === primary }))
}

function ContactList({
  kind,
  rows,
  errors,
  providerDescription,
  onChange,
}: {
  kind: Kind
  rows: Row[]
  errors: Errors
  providerDescription: string
  onChange: (rows: Row[], structural: boolean) => void
}) {
  const fieldset = useRef<HTMLFieldSetElement>(null)
  const addButton = useRef<HTMLButtonElement>(null)
  const focus = useRef<number | 'add' | undefined>(undefined)
  const errorId = useId()

  // the new field after adding a row, the add button after removing one (the removed button can't keep the focus), or the list while the add button is disabled
  useEffect(() => {
    const target = focus.current
    if (target === undefined) return
    focus.current = undefined
    if (target === 'add') (addButton.current?.disabled ? fieldset.current : addButton.current)?.focus()
    else fieldset.current?.querySelector<HTMLElement>(`[data-row="${target}"]`)?.focus()
  })

  function add() {
    const key = nextKey()
    onChange([...rows, { key, value: '', isPrimary: rows.length === 0, fromProvider: false }], true)
    focus.current = key
  }

  function remove(key: number) {
    onChange(withOnePrimary(rows.filter((row) => row.key !== key)), true)
    focus.current = 'add'
  }

  return (
    <fieldset ref={fieldset} tabIndex={-1} aria-describedby={errors.list ? errorId : undefined}>
      <legend>{kind.legend}</legend>
      {errors.list && (
        <p id={errorId} role="alert" className="error">
          {errors.list}
        </p>
      )}
      {rows.length === 0 && <p>None</p>}
      {rows.map((row, index) => (
        <div key={row.key} className="contact-row">
          <TextField
            label={`${kind.fieldLabel} ${index + 1}`}
            data-row={row.key}
            required
            value={row.value}
            error={errors.rows[row.key]}
            readOnly={row.fromProvider}
            description={row.fromProvider ? providerDescription : undefined}
            onChange={(event) => onChange(rows.map((x) => (x.key === row.key ? { ...x, value: event.target.value } : x)), false)}
          />
          <label>
            <input
              type="radio"
              name={kind.property}
              aria-label={`${kind.primaryLabel} ${index + 1}`}
              checked={row.isPrimary}
              onChange={() => onChange(rows.map((x) => ({ ...x, isPrimary: x.key === row.key })), false)}
            />{' '}
            Primary
          </label>
          {!row.fromProvider && (
            <button type="button" onClick={() => remove(row.key)}>
              {`${kind.removeLabel} ${index + 1}`}
            </button>
          )}
        </div>
      ))}
      <button type="button" ref={addButton} disabled={rows.length >= maxRows} onClick={add}>
        {kind.addLabel}
      </button>
    </fieldset>
  )
}

// the email addresses and phone numbers of a person; values from the identity provider can't be removed or changed, but one of them can be primary
export function ContactDetailsForm({
  name,
  person,
  providerDescription,
  onSave,
  onCancel,
  onReload,
}: {
  name: string
  person: Person
  providerDescription: string
  onSave: (body: UpdateContactDetails) => Promise<void>
  onCancel: () => void
  onReload?: () => void // loads the person again, shown after someone else changed it
}) {
  const [emails, setEmails] = useState<Row[]>(() =>
    withOnePrimary((person.emailAddresses ?? []).map((x) => ({ key: nextKey(), value: x.address, isPrimary: x.isPrimary, fromProvider: x.source === 'IdentityProvider' }))),
  )
  const [phones, setPhones] = useState<Row[]>(() =>
    withOnePrimary((person.phoneNumbers ?? []).map((x) => ({ key: nextKey(), value: x.number, isPrimary: x.isPrimary, fromProvider: x.source === 'IdentityProvider' }))),
  )
  const [error, setError] = useState<ApiError>()
  const [emailErrors, setEmailErrors] = useState<Errors>({ rows: {} })
  const [phoneErrors, setPhoneErrors] = useState<Errors>({ rows: {} })
  const [saving, setSaving] = useState(false)
  const [showGeneral, setShowGeneral] = useState(false) // decided when the save fails, so that removing the rows with errors doesn't make it appear
  const saveButton = useRef<HTMLButtonElement>(null)
  const form = useRef<HTMLFormElement>(null)

  // continue at the first field with an error, or the list with an error of its own; else at Save, which lost the focus while it was disabled
  useEffect(() => {
    if (!error || saving) return
    const target = form.current?.querySelector<HTMLElement>('[aria-invalid="true"]') ?? form.current?.querySelector<HTMLElement>('fieldset[aria-describedby]') ?? saveButton.current
    target?.focus()
  }, [error, saving])

  // the errors of a row stay with the row (its key); the error of a list is only valid for the list that was sent
  function mapErrors(kind: Kind, sent: Row[], error: ApiError): Errors {
    const result: Errors = { rows: {} }
    const rowPattern = new RegExp(`^${kind.property}\\[(\\d+)\\]`)
    for (const [property, messages] of Object.entries(error.errors)) {
      const match = rowPattern.exec(property)
      if (match) {
        const row = sent[Number(match[1])]
        if (row) result.rows[row.key] = [result.rows[row.key], ...messages].filter(Boolean).join(' ')
      } else if (property === kind.property) {
        result.list = [result.list, ...messages].filter(Boolean).join(' ')
      }
    }
    return result
  }

  async function save(event: SubmitEvent) {
    event.preventDefault()
    setSaving(true)
    setError(undefined)
    setShowGeneral(false)
    setEmailErrors({ rows: {} })
    setPhoneErrors({ rows: {} })
    const sentEmails = emails
    const sentPhones = phones
    try {
      await onSave({
        emailAddresses: sentEmails.map((row) => ({ address: row.value, isPrimary: row.isPrimary })),
        phoneNumbers: sentPhones.map((row) => ({ number: row.value, isPrimary: row.isPrimary })),
      })
    } catch (error) {
      if (!(error instanceof ApiError)) throw error
      const mappedEmails = mapErrors(emailKind, sentEmails, error)
      const mappedPhones = mapErrors(phoneKind, sentPhones, error)
      setEmailErrors(mappedEmails)
      setPhoneErrors(mappedPhones)
      setShowGeneral(error.status === 412 || !(hasFieldErrors(mappedEmails) || hasFieldErrors(mappedPhones)))
      setError(error)
      setSaving(false) // not after saving: the form is about to close, and a fast second click would save again
    }
  }

  return (
    <form aria-label={name} onSubmit={save} ref={form}>
      <RequiredNote />
      <ContactList
        kind={emailKind}
        rows={emails}
        errors={emailErrors}
        providerDescription={providerDescription}
        onChange={(rows, structural) => {
          setEmails(rows)
          if (structural) setEmailErrors((errors) => ({ rows: errors.rows }))
        }}
      />
      <ContactList
        kind={phoneKind}
        rows={phones}
        errors={phoneErrors}
        providerDescription={providerDescription}
        onChange={(rows, structural) => {
          setPhones(rows)
          if (structural) setPhoneErrors((errors) => ({ rows: errors.rows }))
        }}
      />
      <div className="actions">
        <button className="primary" disabled={saving} ref={saveButton}>Save</button>
        <button type="button" disabled={saving} onClick={onCancel}>Cancel</button>
      </div>
      {error && showGeneral && <ErrorMessage error={error} onRetry={error.status === 412 ? onReload : undefined} />}
    </form>
  )
}
