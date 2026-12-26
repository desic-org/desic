import { useEffect, useRef, useState, type SubmitEvent } from 'react'
import { ApiError, postApi } from '../api'
import { RegisterUser } from '../api-rules'
import { ErrorMessage } from '../shared/ErrorMessage'
import { getBrowserTimeZone } from '../shared/forms/choices'
import { usernamePatternText } from '../shared/forms/fieldProblems'
import { RequiredNote } from '../shared/forms/RequiredNote'
import { TextField } from '../shared/forms/TextField'
import { PageHeading } from '../shared/PageHeading'
import { useSystemMode } from '../shared/systemMode'

// shown to someone who signed in for the first time
export function Register({ onRegistered }: { onRegistered: () => void }) {
  const isReadOnly = useSystemMode() === 'ReadOnly'
  const [username, setUsername] = useState('')
  const [wasTyped, setWasTyped] = useState(false) // also when the field is empty again
  const [error, setError] = useState<ApiError>()
  const [saving, setSaving] = useState(false)
  const [isRefused, setIsRefused] = useState(false) // a later Save was refused by the form, so the general message is about an earlier one
  const form = useRef<HTMLFormElement>(null)

  // a conflict (409) doesn't state the property; here it's about the username, except when the login was registered in the meantime (e.g. in another tab)
  const usernameError = error?.errors.Username?.join(' ') ?? (error?.status === 409 ? error.message : undefined)

  // continue at the first field with an error
  useEffect(() => {
    if (error) form.current?.querySelector<HTMLElement>('[aria-invalid="true"]')?.focus()
  }, [error])

  async function register(event: SubmitEvent) {
    event.preventDefault()
    setSaving(true)
    setError(undefined)
    setIsRefused(false)
    try {
      // saved once, where the identity provider doesn't give them; the user can change them afterwards
      await postApi('/v1/me', { locale: navigator.language, timeZone: getBrowserTimeZone(), username })
      onRegistered()
    } catch (error) {
      if (!(error instanceof ApiError)) throw error
      setError(error)
      setSaving(false)
    }
  }

  if (isReadOnly && !wasTyped) {
    return (
      <section>
        <PageHeading>Register</PageHeading>
        <p>You can't register at the moment, because nothing can be changed on this site. Please come back later.</p>
        <button className="primary" onClick={onRegistered}>Try again</button>
      </section>
    )
  }

  return (
    <section>
      <PageHeading>Register</PageHeading>
      <p>Choose a username to finish creating your account.</p>
      <form onSubmit={register} onInvalidCapture={() => setIsRefused(true)} ref={form}>
        <RequiredNote />
        <TextField
          label="Username"
          description={`At least ${RegisterUser.username.minLength} characters: letters, digits, and . _ - between them`}
          error={usernameError}
          patternText={usernamePatternText}
          rules={RegisterUser.username}
          value={username}
          onChange={(text) => {
            setUsername(text)
            setWasTyped(true)
          }}
          autoComplete="username"
          autoFocus
          required
        />
        <button className="primary" disabled={saving}>Register</button>
      </form>
      {error && !isRefused && !usernameError && <ErrorMessage error={error} isForm />}
    </section>
  )
}
