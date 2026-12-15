import { useEffect, useRef, useState, type SubmitEvent } from 'react'
import { ApiError, postApi } from '../api'
import { RegisterUser } from '../api-rules'
import { getBrowserTimeZone } from '../choices'
import { ErrorMessage } from './ErrorMessage'
import { PageHeading } from './PageHeading'
import { RequiredNote } from './RequiredNote'
import { TextField } from './TextField'

// shown to someone who signed in for the first time
export function Register({ onRegistered }: { onRegistered: () => void }) {
  const [username, setUsername] = useState('')
  const [isChanged, setIsChanged] = useState(false) // since the last error, which isn't shown at the field any more then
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

  function changeUsername(text: string) {
    setUsername(text)
    setIsChanged(true)
  }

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
      setIsChanged(false)
      setSaving(false)
    }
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
          error={isChanged ? undefined : usernameError}
          patternText="can only have letters (a-z), digits, and . _ - between them"
          rules={RegisterUser.username}
          value={username}
          onChange={changeUsername}
          autoComplete="username"
          autoFocus
          required
        />
        <button className="primary" disabled={saving}>Register</button>
      </form>
      {error && !isRefused && !usernameError && <ErrorMessage error={error} />}
    </section>
  )
}
