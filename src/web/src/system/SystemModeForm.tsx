import { useEffect, useRef, useState, type SubmitEvent } from 'react'
import { ApiError, saveApi, type SystemMode, type SystemStatus } from '../api'
import { UpdateSystemStatus } from '../api-rules'
import { ErrorMessage } from '../shared/ErrorMessage'
import { namePatternText } from '../shared/forms/fieldProblems'
import { SelectField } from '../shared/forms/SelectField'
import { TextField } from '../shared/forms/TextField'

// from the least to the most strict one
const modes: readonly (readonly [SystemMode, string])[] = [
  ['Normal', 'Normal'],
  ['ReadOnly', 'Read-only: nothing can be changed'],
]

// chooses the mode of the system and the message for everyone; the last one who saves counts, so there is no ETag
export function SystemModeForm({ onSaved, status }: { onSaved: () => void; status: SystemStatus }) {
  const [mode, setMode] = useState(status.mode)
  const [message, setMessage] = useState(status.message ?? '')
  const [error, setError] = useState<ApiError>()
  const [saving, setSaving] = useState(false)
  const form = useRef<HTMLFormElement>(null)
  const saveButton = useRef<HTMLButtonElement>(null)
  const messageError = error?.errors.Message?.join(' ')

  // continue at the field when it has the error, else at Save, which lost the focus while it was disabled
  useEffect(() => {
    if (!error || saving) return
    const target = form.current?.querySelector<HTMLElement>('[aria-invalid="true"]') ?? saveButton.current
    target?.focus()
  }, [error, saving])

  async function save(event: SubmitEvent) {
    event.preventDefault()
    setSaving(true)
    setError(undefined)
    try {
      await saveApi('/v1/system-status', {}, { message: message || null, mode })
      onSaved()
    } catch (error) {
      if (!(error instanceof ApiError)) throw error
      setError(error)
    }
    setSaving(false)
  }

  return (
    <form ref={form} aria-label="Change the mode" onSubmit={save}>
      {status.minimumMode !== 'Normal' && <p>The configuration of the server doesn't allow a less strict mode.</p>}
      <SelectField label="Mode" value={mode} choices={modes.slice(modes.findIndex(([x]) => x === status.minimumMode))} onChange={setMode} />
      <TextField
        label="Message"
        description="Why and until when, with the time zone. Everyone who can sign in can see it, also without being registered, so write nothing internal"
        error={messageError}
        patternText={namePatternText}
        rules={UpdateSystemStatus.message}
        value={message}
        onChange={setMessage}
        className="wide"
      />
      <div className="actions">
        <button className="primary" disabled={saving} ref={saveButton}>Save</button>
      </div>
      {error && !messageError && <ErrorMessage error={error} />}
    </form>
  )
}
