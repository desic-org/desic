import { useEffect, useRef, useState, type SubmitEvent } from 'react'
import { ApiError, type Person } from '../api'
import { ErrorMessage } from './ErrorMessage'
import { joinNames } from './personName'
import { RequiredNote } from './RequiredNote'
import { TextField } from './TextField'

// the editable values of a person; null when empty, except the display name, which is required
export interface PersonValues {
  displayName: string
  givenName: string | null
  familyName: string | null
  locale: string | null
  timeZone: string | null
}

const fields = [
  { key: 'givenName', label: 'Given name', property: 'GivenName' },
  { key: 'familyName', label: 'Family name', property: 'FamilyName' },
  { key: 'displayName', label: 'Display name', property: 'DisplayName', required: true }, // after the names that it is suggested from
  { key: 'locale', label: 'Locale', property: 'Locale' },
  { key: 'timeZone', label: 'Time zone', property: 'TimeZone' },
] as const

type Values = Record<keyof PersonValues, string>

// the values at the start; someone without a display name gets the suggested one
function getValues(person?: Person): Values {
  const values = Object.fromEntries(fields.map(({ key }) => [key, person?.[key] ?? ''])) as Values
  return { ...values, displayName: values.displayName || joinNames(values.givenName, values.familyName) }
}

// values whose source is the identity provider can't be changed here, since the provider sets them again at the next sign in
export function PersonForm({
  name,
  person,
  providerDescription,
  onSave,
  onCancel,
  onReload,
}: {
  name: string
  person?: Person
  providerDescription: string
  onSave: (body: PersonValues) => Promise<void>
  onCancel: () => void
  onReload?: () => void // loads the person again, shown after someone else changed it
}) {
  const [values, setValues] = useState(() => getValues(person))
  // whether the display name still follows the given and family name: until another one is typed, and never when it comes from the identity provider
  const [isSuggested, setIsSuggested] = useState(() => person?.displayNameSource !== 'IdentityProvider' && values.displayName === joinNames(values.givenName, values.familyName))
  const [error, setError] = useState<ApiError>()
  const [saving, setSaving] = useState(false)
  const form = useRef<HTMLFormElement>(null)
  const saveButton = useRef<HTMLButtonElement>(null)

  // continue at the first field with an error, else at Save, which lost the focus while it was disabled
  useEffect(() => {
    if (!error || saving) return
    const target = form.current?.querySelector<HTMLElement>('[aria-invalid="true"]') ?? saveButton.current
    target?.focus()
  }, [error, saving])

  function change(key: keyof PersonValues, value: string) {
    const changed = { ...values, [key]: value }
    if (key === 'displayName') setIsSuggested(value === '')
    else if (isSuggested && (key === 'givenName' || key === 'familyName')) changed.displayName = joinNames(changed.givenName, changed.familyName)
    setValues(changed)
  }

  async function save(event: SubmitEvent) {
    event.preventDefault()
    setSaving(true)
    setError(undefined)
    try {
      const orNull = (value: string) => (value === '' ? null : value)
      await onSave({
        displayName: values.displayName,
        givenName: orNull(values.givenName),
        familyName: orNull(values.familyName),
        locale: orNull(values.locale),
        timeZone: orNull(values.timeZone),
      })
    } catch (error) {
      if (!(error instanceof ApiError)) throw error
      setError(error)
      setSaving(false) // not after saving: the form is about to close, and a fast second click would save again
    }
  }

  const fieldErrors = fields.map(({ property }) => error?.errors[property]?.join(' '))
  return (
    <form aria-label={name} onSubmit={save} ref={form}>
      <RequiredNote />
      {fields.map(({ key, label, ...field }, index) => {
        const fromProvider = person?.[`${key}Source`] === 'IdentityProvider'
        return (
          <TextField
            key={key}
            label={label}
            error={fieldErrors[index]}
            value={values[key]}
            onChange={(event) => change(key, event.target.value)}
            required={'required' in field}
            readOnly={fromProvider}
            description={fromProvider ? providerDescription : undefined}
          />
        )
      })}
      <div className="actions">
        <button className="primary" disabled={saving} ref={saveButton}>Save</button>
        <button type="button" disabled={saving} onClick={onCancel}>Cancel</button>
      </div>
      {error && (error.status === 412 || !fieldErrors.some(Boolean)) && <ErrorMessage error={error} onRetry={error.status === 412 ? onReload : undefined} />}
    </form>
  )
}
