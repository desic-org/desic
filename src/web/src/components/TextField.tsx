import { useId, type ComponentProps } from 'react'

// an input with its label, an optional description and its error message, linked so that screen readers read them together; the other properties are those of the input
export function TextField({ description, error, label, ...inputProps }: ComponentProps<'input'> & { description?: string; error?: string; label: string }) {
  const id = useId()
  const errorId = `${id}-error`
  const descriptionId = `${id}-description`
  const describedBy = [description && descriptionId, error && errorId].filter(Boolean).join(' ') || undefined
  return (
    <div className="field">
      <label htmlFor={id}>{label}</label>
      <input {...inputProps} id={id} aria-describedby={describedBy} aria-invalid={!!error} />
      {description && <p id={descriptionId} className="description">{description}</p>}
      {error && <p id={errorId} role="alert" className="error">{error}</p>}
    </div>
  )
}
