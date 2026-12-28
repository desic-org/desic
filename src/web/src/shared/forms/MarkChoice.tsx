import { useEffect, useRef, type ComponentProps } from 'react'
import { ChoiceField } from './ChoiceField'

// a field on the page of an item to mark something from a list to be added to it, e.g. a permission to a role
// choosing is enough, because nothing is saved yet and each one can be undone; the focus stays in the field, to choose the next one
export function MarkChoice({ disabled, label, onChoose, onClose, ...props }: Pick<ComponentProps<typeof ChoiceField>, 'choices' | 'given' | 'search' | 'status'> & {
  disabled: boolean // while the page is saving
  label: string // what is added, e.g. "Permission"
  onChoose: (value: string, text: string) => void
  onClose: () => void
}) {
  const element = useRef<HTMLFieldSetElement>(null)
  useEffect(() => element.current?.querySelector('input')?.focus(), [])

  return (
    <fieldset
      ref={element}
      className="mark-choice"
      aria-label={`Add ${label.toLowerCase()}`}
      disabled={disabled}
      onKeyDown={(event) => {
        // the focus stays in the field after Enter has chosen something, so another Enter would save the form that this is in, e.g. of a new role
        if (event.key === 'Enter' && event.target instanceof HTMLInputElement) event.preventDefault()
      }}
    >
      <ChoiceField {...props} emptyText="Choose..." label={label} value="" onChange={(value, text) => value !== '' && onChoose(value, text)} />
      <div className="actions">
        <button type="button" onClick={onClose}>Close</button>
      </div>
    </fieldset>
  )
}
