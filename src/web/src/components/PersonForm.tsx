import { useEffect, useMemo, useRef, useState, type SubmitEvent } from 'react'
import { ApiError, getUrl, type Person } from '../api'
import { UpdatePerson } from '../api-rules'
import { canonicalLocale, canonicalTimeZone, getLocaleChoices, getTimeZoneChoices, localeName, timeZoneName, withSaved } from '../choices'
import { useApi } from '../useApi'
import { ChoiceField } from './ChoiceField'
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
  { key: 'locale', label: 'Locale', property: 'Locale', list: 'locales' },
  { key: 'timeZone', label: 'Time zone', property: 'TimeZone', list: 'timeZones' },
] as const

type Values = Record<keyof PersonValues, string>

// the values at the start; someone without a display name gets the suggested one
function getValues(person?: Person): Values {
  const values = Object.fromEntries(fields.map(({ key }) => [key, person?.[key] ?? ''])) as Values
  return { ...values, displayName: values.displayName || joinNames(values.givenName, values.familyName) }
}

const allEntries = { Count: 1000 } // the most that the api returns for these two lists, and more than they have (a test of the api checks that); without it the api returns 50

const nameOf = { locales: localeName, timeZones: timeZoneName }

// the lists to choose from, with the saved values; the other fields can also be used while a list isn't there
function useChoices(person?: Person) {
  const locales = useApi(getUrl('/v1/cldr-locales', { query: allEntries }))
  const timeZones = useApi(getUrl('/v1/iana-time-zones', { query: allEntries }))
  const localeChoices = useMemo(() => withSaved(getLocaleChoices((locales.data?.items ?? []).map((x) => x.tag)), person?.locale, canonicalLocale, localeName), [locales.data, person?.locale])
  const timeZoneChoices = useMemo(() => withSaved(getTimeZoneChoices(timeZones.data?.items ?? []), person?.timeZone, canonicalTimeZone, timeZoneName), [timeZones.data, person?.timeZone])
  const getStatus = ({ data, error }: { data?: unknown; error?: ApiError }) => (error ? 'The list could not be loaded' : data ? undefined : 'Loading...')
  return { locales: { choices: localeChoices, status: getStatus(locales) }, timeZones: { choices: timeZoneChoices, status: getStatus(timeZones) } }
}

// values whose source is the identity provider can't be changed here, since the provider sets them again at the next sign in
export function PersonForm({
  name,
  noValue,
  person,
  providerDescription,
  onSave,
  onCancel,
  onReload,
}: {
  name: string
  noValue: string // how the form says that there is no locale or time zone
  person?: Person
  providerDescription: string
  onSave: (body: PersonValues) => Promise<void>
  onCancel: () => void
  onReload?: () => void // loads the person again, shown after someone else changed it
}) {
  const [values, setValues] = useState(() => getValues(person))
  // whether the display name still follows the given and family name: until another one is typed, and never when it comes from the identity provider
  const [isSuggested, setIsSuggested] = useState(() => person?.displayNameSource !== 'IdentityProvider' && values.displayName === joinNames(values.givenName, values.familyName))
  const [changedKeys, setChangedKeys] = useState<string[]>([]) // since the last error: the errors of these fields aren't shown any more
  const [error, setError] = useState<ApiError>()
  const [saving, setSaving] = useState(false)
  const [isRefused, setIsRefused] = useState(false) // a later Save was refused by the form, so the general message is about an earlier one
  const form = useRef<HTMLFormElement>(null)
  const lists = useChoices(person)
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
    setChangedKeys([...changedKeys, ...fields.map((field) => field.key).filter((key) => changed[key] !== values[key])])
  }

  async function save(event: SubmitEvent) {
    event.preventDefault()
    setSaving(true)
    setError(undefined)
    setIsRefused(false)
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
      setChangedKeys([])
      setSaving(false) // not after saving: the form is about to close, and a fast second click would save again
    }
  }

  const fieldErrors = fields.map(({ property }) => error?.errors[property]?.join(' '))
  return (
    <form onInvalidCapture={() => setIsRefused(true)} aria-label={name} onSubmit={save} ref={form}>
      <RequiredNote />
      {fields.map(({ key, label, ...field }, index) => {
        const fromProvider = person?.[`${key}Source`] === 'IdentityProvider'
        if ('list' in field && !fromProvider) {
          return (
            <ChoiceField
              key={key}
              label={label}
              emptyText={noValue}
              error={changedKeys.includes(key) ? undefined : fieldErrors[index]}
              {...lists[field.list]}
              value={values[key]}
              onChange={(value) => change(key, value)}
            />
          )
        }
        return (
          <TextField
            key={key}
            label={label}
            error={changedKeys.includes(key) ? undefined : fieldErrors[index]}
            patternText={'list' in field ? undefined : 'has a hidden character, probably copied with the text. Type it again'}
            rules={'list' in field ? undefined : UpdatePerson[key]}
            value={'list' in field ? nameOf[field.list](values[key]) : values[key]}
            onChange={(text) => change(key, text)}
            required={'required' in field}
            readOnly={fromProvider}
            className={'list' in field ? 'wide' : undefined}
            description={fromProvider ? providerDescription : undefined}
          />
        )
      })}
      <div className="actions">
        <button className="primary" disabled={saving} ref={saveButton}>Save</button>
        <button type="button" disabled={saving} onClick={onCancel}>Cancel</button>
      </div>
      {error && !isRefused && (error.status === 412 || !fieldErrors.some(Boolean)) && <ErrorMessage error={error} onRetry={error.status === 412 ? onReload : undefined} />}
    </form>
  )
}
