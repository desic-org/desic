import { useEffect, useRef, useState, type KeyboardEvent, type SubmitEvent } from 'react'
import { ApiError, getUrl, postApi, problemTypes } from '../api'
import { RegisterUser } from '../api-rules'
import { ErrorMessage } from '../shared/ErrorMessage'
import { keepFocus } from '../shared/focusOrHeading'
import { getBrowserTimeZone } from '../shared/forms/choices'
import { usernamePatternText } from '../shared/forms/fieldProblems'
import { RequiredNote } from '../shared/forms/RequiredNote'
import { TextField } from '../shared/forms/TextField'
import { PageHeading } from '../shared/PageHeading'
import { useSystemMode } from '../shared/systemMode'
import { useApi } from '../shared/useApi'

interface Props {
  onRegistered: () => void
}

// shown to someone who signed in for the first time
export function Register({ onRegistered }: Props) {
  const { data, error } = useApi(getUrl('/v1/me/username-suggestion'))

  // the heading is there from the start and stays the same element, because App moves the focus to it after the system was down
  return (
    <section>
      <PageHeading>Register</PageHeading>
      {/* the form waits for the suggestion, so that a name never appears while someone is typing; it is no problem when there is none, or when it can't be loaded */}
      {data || error ? <RegisterForm onRegistered={onRegistered} suggestion={data?.username ?? ''} /> : <p>Loading...</p>}
    </section>
  )
}

function RegisterForm({ onRegistered, suggestion: currentSuggestion }: Props & { suggestion: string }) {
  const isReadOnly = useSystemMode() === 'ReadOnly'
  const [suggestion] = useState(currentSuggestion) // one that arrives later isn't used, e.g. after the system was down
  const [username, setUsername] = useState(suggestion)
  const [wasTyped, setWasTyped] = useState(false) // also when the field is empty again, or when Register was clicked with the suggestion
  const [error, setError] = useState<ApiError>()
  const [taken, setTaken] = useState<{ username: string; withNumber: string }>() // the name that was refused, and what is offered instead of it
  const [saving, setSaving] = useState(false)
  const [isRefused, setIsRefused] = useState(false) // a later Save was refused by the form, so the general message is about an earlier one
  const form = useRef<HTMLFormElement>(null)
  const registerButton = useRef<HTMLButtonElement>(null)

  // a conflict (409) doesn't state the property; here it's about the username, except when the login was registered in the meantime (e.g. in another tab)
  const usernameError = error?.errors.Username?.join(' ') ?? (error?.status === 409 ? error.message : undefined)

  // continue at the field when it has the error, else at Register, which lost the focus while it was disabled
  useEffect(() => {
    if (!error || saving) return
    const target = form.current?.querySelector<HTMLElement>('[aria-invalid="true"]') ?? registerButton.current
    target?.focus()
  }, [error, saving])

  async function register(event: SubmitEvent) {
    event.preventDefault()
    setWasTyped(true) // the answer can say that the system is read-only now, and an open form never disappears
    setSaving(true)
    setError(undefined)
    setTaken(undefined)
    setIsRefused(false)
    try {
      // saved once, where the identity provider doesn't give them; the user can change them afterwards
      await postApi('/v1/me', { locale: navigator.language, timeZone: getBrowserTimeZone(), username })
      onRegistered()
    } catch (error) {
      if (!(error instanceof ApiError)) throw error
      setError(error)
      if (error.type === problemTypes.usernameExists) setTaken({ username, withNumber: addNumber(username) })
      setSaving(false)
    }
  }

  // holding Enter down on the button with another name would also register with it, because the focus is in the field then
  function ignoreHeldEnter(event: KeyboardEvent) {
    if (event.key === 'Enter' && event.repeat) event.preventDefault()
  }

  function chooseName(name: string) {
    setUsername(name)
    form.current!.querySelector('input')!.focus() // the button is gone now
  }

  if (isReadOnly && !wasTyped) {
    return (
      <>
        <p>You can't register at the moment, because nothing can be changed on this site. Please come back later.</p>
        <button className="primary" ref={keepFocus} onClick={onRegistered}>Try again</button>
      </>
    )
  }

  return (
    <>
      <p>
        Choose a username to finish creating your account. Other users can see it.
        {suggestion && " We filled in a name from your login. Change it if you don't want others to know it."}
      </p>
      <form onSubmit={register} onInvalidCapture={() => setIsRefused(true)} onKeyDown={ignoreHeldEnter} ref={form}>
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
          autoFocus={username === ''} // otherwise one Enter would register someone who hasn't read anything, which can't be undone
          required
        />
        {taken && taken.username === username.trim() && (
          <p>
            <button type="button" onClick={() => chooseName(taken.withNumber)}>Use {taken.withNumber}</button>
          </p>
        )}
        <button className="primary" disabled={saving} ref={registerButton}>Register</button>
      </form>
      {error && !isRefused && !usernameError && <ErrorMessage error={error} isForm />}
    </>
  )
}

// e.g. jane.doe becomes jane.doe.48213, and that one gets another number; the site doesn't know whether it is free, but that is very likely
function addNumber(username: string): string {
  const number = `.${String(Math.floor(Math.random() * 100_000)).padStart(5, '0')}`
  const name = username.replace(/\.\d{5}$/, '').slice(0, RegisterUser.username.maxLength - number.length)
  return name.replace(/[._-]+$/, '') + number // a separator can be left where it was cut
}
