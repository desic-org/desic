import { useEffect, useRef, useState, type ComponentProps, type ReactNode, type SubmitEvent } from 'react'
import { ApiError } from '../../api'
import { ErrorMessage } from '../ErrorMessage'
import { RequiredNote } from './RequiredNote'
import { TextField } from './TextField'

// the form of an item that has only one value to enter, e.g. the name of a role
// children: what else belongs to the form, between the field and the buttons, e.g. the permissions of a new role; nothing in it may change while it is saving
export function SingleFieldForm({
  children,
  initialValue = '',
  name,
  onCancel,
  onChange,
  onReload,
  onSave,
  property,
  ...field
}: Pick<ComponentProps<typeof TextField>, 'description' | 'label' | 'patternText' | 'rules'> & {
  children?: (saving: boolean) => ReactNode
  initialValue?: string
  name: string // of the form, for screen readers
  onCancel: () => void
  onChange?: (value: string) => void // while typing
  onReload?: () => void // loads the item again, shown after someone else changed it
  onSave: (value: string) => Promise<void>
  property: string // what the api calls the value in its validation errors
}) {
  const [value, setValue] = useState(initialValue)
  const [error, setError] = useState<ApiError>()
  const [saving, setSaving] = useState(false)
  const [isRefused, setIsRefused] = useState(false) // a later Save was refused by the form, so the general message is about an earlier one
  const form = useRef<HTMLFormElement>(null)
  const saveButton = useRef<HTMLButtonElement>(null)
  const fieldError = error?.errors[property]?.join(' ') ?? (error?.status === 409 ? error.message : undefined) // a conflict (409) doesn't state the property, but there is only one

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
    setIsRefused(false)
    try {
      await onSave(value)
    } catch (error) {
      if (!(error instanceof ApiError)) throw error
      setError(error)
      setSaving(false) // not after saving: the form is about to close, and a fast second click would save again
    }
  }

  return (
    <form ref={form} aria-label={name} onInvalidCapture={() => setIsRefused(true)} onSubmit={save}>
      <RequiredNote />
      <TextField
        {...field}
        error={fieldError}
        value={value}
        onChange={(value) => {
          setValue(value)
          onChange?.(value)
        }}
        required
      />
      {children?.(saving)}
      <div className="actions">
        <button className="primary" disabled={saving} ref={saveButton}>Save</button>
        <button type="button" disabled={saving} onClick={onCancel}>Cancel</button>
      </div>
      {error && !isRefused && !fieldError && <ErrorMessage error={error} isForm onRetry={error.status === 412 ? onReload : undefined} />}
    </form>
  )
}
