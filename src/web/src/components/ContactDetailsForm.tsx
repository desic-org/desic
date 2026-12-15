import { useEffect, useId, useLayoutEffect, useMemo, useRef, useState, type ReactNode, type SubmitEvent } from 'react'
import { ApiError, getUrl, type Person, type UpdateContactDetails } from '../api'
import { findCountryOfTimeZone, formatPhoneNumber, getPhoneInput, isSameNumber, readPhoneNumber, type PhoneInput } from '../phoneNumbers'
import { useApi } from '../useApi'
import { ErrorMessage } from './ErrorMessage'
import { PhoneNumberField } from './PhoneNumberField'
import { RequiredNote } from './RequiredNote'
import { TextField } from './TextField'

const maxRows = 10

// never reused, so that the errors of a removed row can't end up at a new one
let lastKey = 0
const nextKey = () => ++lastKey

// a row has its own key, so that what is typed and the errors stay with it when other rows are added or removed
interface Row<T> {
  key: number
  value: T
  isPrimary: boolean
  fromProvider: boolean
}

// a phone number is sent as it was saved until it is changed
interface Phone extends PhoneInput {
  saved?: PhoneInput & { number: string }
}

interface Kind {
  property: 'EmailAddresses' | 'PhoneNumbers'
  legend: string
  addLabel: string
  removeLabel: string // followed by the number of the row
  primaryLabel: string // followed by the number of the row
}

const emailKind: Kind = { property: 'EmailAddresses', legend: 'Email addresses', addLabel: 'Add email address', removeLabel: 'Remove email address', primaryLabel: 'Primary email address' }
const phoneKind: Kind = { property: 'PhoneNumbers', legend: 'Phone numbers', addLabel: 'Add phone number', removeLabel: 'Remove phone number', primaryLabel: 'Primary phone number' }

type Errors = { rows: Record<number, string>; list?: string } // rows by their key

const noErrors: Errors = { rows: {} }

const hasFieldErrors = (errors: Errors) => errors.list !== undefined || Object.keys(errors.rows).length > 0

// what is sent, and why that can't be right, by the key of a row
interface Values {
  refused: Record<number, string>
  sent: Record<number, string>
}

const readEmails = (rows: Row<string>[]): Values => ({ refused: {}, sent: Object.fromEntries(rows.map(({ key, value }) => [key, value])) })

// what wasn't changed is never refused
function readPhones(rows: Row<Phone>[]): Values {
  const values: Values = { refused: {}, sent: {} }
  for (const { key, value } of rows) {
    const result = value.saved && isSameNumber(value, value.saved) ? { number: value.saved.number } : readPhoneNumber(value)
    if ('error' in result) values.refused[key] = result.error
    values.sent[key] = 'number' in result ? result.number : value.text
  }
  return values
}

// the errors that are left after a change: of a row until its value is another one that isn't refused, and of a list until anything in it is another one
// a row without an error doesn't get one before the next Save, since a number is never right while it is typed
function getErrorsLeft(errors: Errors, before: Values, after: Values): Errors {
  const rows: Errors['rows'] = {}
  for (const key of Object.keys(errors.rows).map(Number)) {
    if (key in after.refused) rows[key] = after.refused[key]
    else if (after.sent[key] === before.sent[key]) rows[key] = errors.rows[key]
  }
  return { list: JSON.stringify(after.sent) === JSON.stringify(before.sent) ? errors.list : undefined, rows }
}

// the api requires exactly one primary row in a list that isn't empty
function withOnePrimary<T>(rows: Row<T>[]): Row<T>[] {
  if (rows.length === 0 || rows.filter((row) => row.isPrimary).length === 1) return rows
  const primary = rows.find((row) => row.isPrimary) ?? rows[0]
  return rows.map((row) => ({ ...row, isPrimary: row === primary }))
}

function ContactList<T>({
  kind,
  rows,
  errors,
  newValue,
  onChange,
  children,
}: {
  kind: Kind
  rows: Row<T>[]
  errors: Errors
  newValue: T // of a row that is added
  onChange: (rows: Row<T>[]) => void
  children: (row: Row<T>, number: number, change: (value: T) => void) => ReactNode // the fields of a row, with data-row for the one that gets the focus after adding it
}) {
  const fieldset = useRef<HTMLFieldSetElement>(null)
  const addButton = useRef<HTMLButtonElement>(null)
  const focus = useRef<number | 'add' | undefined>(undefined)
  const errorId = useId()

  // the new field after adding a row, the add button after removing one (the removed button can't keep the focus), or the list while the add button is disabled
  // a layout effect: useEffect can still run for the render before the click (e.g. when a list arrives at that moment), when the new row isn't there yet
  useLayoutEffect(() => {
    const target = focus.current
    if (target === undefined) return
    focus.current = undefined
    if (target === 'add') (addButton.current?.disabled ? fieldset.current : addButton.current)?.focus()
    else fieldset.current?.querySelector<HTMLElement>(`[data-row="${target}"]`)?.focus()
  })

  function add() {
    const key = nextKey()
    onChange([...rows, { key, value: newValue, isPrimary: rows.length === 0, fromProvider: false }])
    focus.current = key
  }

  function remove(key: number) {
    onChange(withOnePrimary(rows.filter((row) => row.key !== key)))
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
          {children(row, index + 1, (value) => onChange(rows.map((x) => (x.key === row.key ? { ...x, value } : x))))}
          <label className="primary-choice">
            <input
              type="radio"
              name={kind.property}
              aria-label={`${kind.primaryLabel} ${index + 1}`}
              checked={row.isPrimary}
              onChange={() => onChange(rows.map((x) => ({ ...x, isPrimary: x.key === row.key })))}
            />{' '}
            Primary
          </label>
          {!row.fromProvider && (
            <button type="button" className="icon" aria-label={`${kind.removeLabel} ${index + 1}`} title={`${kind.removeLabel} ${index + 1}`} onClick={() => remove(row.key)}>
              <svg viewBox="0 0 16 16" aria-hidden="true"><path d="M2.5 4.5h11M6 4.5v-2h4v2M4 4.5l.6 9h6.8l.6-9M6.7 7v4M9.3 7v4" /></svg>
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
  timeZoneIfNotSet,
  onSave,
  onCancel,
  onReload,
}: {
  name: string
  person: Person
  providerDescription: string
  timeZoneIfNotSet?: string // the one of the browser, only for the user's own person: it says nothing about where someone else is
  onSave: (body: UpdateContactDetails) => Promise<void>
  onCancel: () => void
  onReload?: () => void // loads the person again, shown after someone else changed it
}) {
  const [emails, setEmails] = useState<Row<string>[]>(() =>
    withOnePrimary((person.emailAddresses ?? []).map((x) => ({ key: nextKey(), value: x.address, isPrimary: x.isPrimary, fromProvider: x.source === 'IdentityProvider' }))),
  )
  const [phones, setPhones] = useState<Row<Phone>[]>(() =>
    withOnePrimary(
      (person.phoneNumbers ?? []).map(({ number, isPrimary, source }) => {
        const input = getPhoneInput(number)
        return { key: nextKey(), value: { ...input, saved: { ...input, number } }, isPrimary, fromProvider: source === 'IdentityProvider' }
      }),
    ),
  )
  const timeZones = useApi(getUrl('/v1/iana-time-zones', { query: { Count: 1000 } })) // all of them, as in PersonForm
  const timeZone = person.timeZone ?? timeZoneIfNotSet
  // the country of a new number, or none while the list isn't there; found once, not for every key, since an old name of a time zone takes long enough to notice while typing
  const country = useMemo(() => (timeZone ? findCountryOfTimeZone(timeZones.data?.items ?? [], timeZone) : ''), [timeZone, timeZones.data])
  const [error, setError] = useState<ApiError>()
  const [emailErrors, setEmailErrors] = useState(noErrors)
  const [phoneErrors, setPhoneErrors] = useState(noErrors)
  const [saving, setSaving] = useState(false)
  const [showGeneral, setShowGeneral] = useState(false) // decided when the save fails, so that removing the rows with errors doesn't make it appear
  const saveButton = useRef<HTMLButtonElement>(null)
  const form = useRef<HTMLFormElement>(null)
  const focusError = useRef(false)

  // continue at the first field with an error, or the list with an error of its own; else at Save, which lost the focus while it was disabled
  useEffect(() => {
    if (!error || saving) return
    const target = form.current?.querySelector<HTMLElement>('[aria-invalid="true"]') ?? form.current?.querySelector<HTMLElement>('fieldset[aria-describedby]') ?? saveButton.current
    target?.focus()
  }, [error, saving])

  // the same when nothing was sent, because a number can't be right
  useLayoutEffect(() => {
    if (!focusError.current) return
    focusError.current = false
    form.current?.querySelector<HTMLElement>('[aria-invalid="true"]')?.focus()
  })

  // the errors of a row stay with the row (its key)
  function mapErrors(kind: Kind, sent: Row<unknown>[], error: ApiError): Errors {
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
    const { refused, sent } = readPhones(phones)
    if (Object.keys(refused).length > 0) {
      setError(undefined)
      setPhoneErrors({ rows: refused })
      focusError.current = true
      return
    }
    setSaving(true)
    setError(undefined)
    setShowGeneral(false)
    setEmailErrors(noErrors)
    setPhoneErrors(noErrors)
    try {
      await onSave({
        emailAddresses: emails.map((row) => ({ address: row.value, isPrimary: row.isPrimary })),
        phoneNumbers: phones.map((row) => ({ number: sent[row.key], isPrimary: row.isPrimary })),
      })
    } catch (error) {
      if (!(error instanceof ApiError)) throw error
      const mappedEmails = mapErrors(emailKind, emails, error)
      const mappedPhones = mapErrors(phoneKind, phones, error)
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
        newValue=""
        onChange={(rows) => {
          setEmails(rows)
          setEmailErrors((errors) => getErrorsLeft(errors, readEmails(emails), readEmails(rows)))
        }}
      >
        {(row, number, change) => (
          <TextField
            label={`Email address ${number}`}
            data-row={row.key}
            required
            value={row.value}
            error={emailErrors.rows[row.key]}
            readOnly={row.fromProvider}
            description={row.fromProvider ? providerDescription : undefined}
            onChange={(event) => change(event.target.value)}
          />
        )}
      </ContactList>
      <ContactList
        kind={phoneKind}
        rows={phones}
        errors={phoneErrors}
        newValue={{ country, text: '' }}
        onChange={(rows) => {
          setPhones(rows)
          setPhoneErrors((errors) => getErrorsLeft(errors, readPhones(phones), readPhones(rows)))
        }}
      >
        {(row, number, change) =>
          row.fromProvider ? (
            <TextField label={`Phone number ${number}`} value={formatPhoneNumber(row.value.saved!.number)} error={phoneErrors.rows[row.key]} readOnly description={providerDescription} />
          ) : (
            <PhoneNumberField
              number={number}
              rowKey={row.key}
              value={row.value}
              saved={row.value.saved}
              error={phoneErrors.rows[row.key]}
              onChange={(input) => change({ ...row.value, ...input })}
            />
          )
        }
      </ContactList>
      <div className="actions">
        <button className="primary" disabled={saving} ref={saveButton}>Save</button>
        <button type="button" disabled={saving} onClick={onCancel}>Cancel</button>
      </div>
      {error && showGeneral && <ErrorMessage error={error} onRetry={error.status === 412 ? onReload : undefined} />}
    </form>
  )
}
