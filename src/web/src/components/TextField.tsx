import { useId, type ComponentProps } from 'react'

// an input with its label, an optional description and its error message, linked so that screen readers read them together; the other properties are those of the input
// a required field gets an asterisk, except when it is read-only: then there is nothing to fill in; explain it once per form with RequiredNote
export function TextField({ description, error, label, required, ...inputProps }: ComponentProps<'input'> & { description?: string; error?: string; label: string }) {
  const id = useId()
  const errorId = `${id}-error`
  const descriptionId = `${id}-description`
  const describedBy = [description && descriptionId, error && errorId].filter(Boolean).join(' ') || undefined
  const isRequired = required && !inputProps.readOnly
  return (
    <div className="field">
      <label htmlFor={id} className={isRequired ? 'required' : undefined}>{label}</label>
      <input {...inputProps} id={id} required={isRequired} aria-describedby={describedBy} aria-invalid={!!error} />
      {description && <p id={descriptionId} className="description">{description}</p>}
      {error && <p id={errorId} role="alert" className="error">{error}</p>}
    </div>
  )
}
