import { useEffect, useRef, useState, type ComponentProps, type SubmitEvent } from 'react'
import { ApiError } from '../../api'
import { ErrorMessage } from '../ErrorMessage'
import { ChoiceField } from './ChoiceField'
import { nameOf } from './fieldProblems'

const focusField = (form: HTMLFormElement | null) => form?.querySelector('input')?.focus()

// a small form on the page of an item to add something from a list to it, e.g. a permission to a role
// choosing alone saves nothing, only "Add" does; the form stays open after that, to add another one
export function AddChoice({
  choices,
  given,
  label,
  onAdd,
  onClose,
  saving,
  search,
  setSaving,
  status,
}: Pick<ComponentProps<typeof ChoiceField>, 'choices' | 'search' | 'status'> & {
  given: readonly string[] // what the item already has, which is shown but can't be chosen: when it is left out, Enter chooses the next one that is found
  label: string // what is added, e.g. "Permission"
  onAdd: (value: string) => Promise<void>
  onClose: () => void
  saving: boolean // a state of the page, which can't close the form in the meantime: its error would get lost
  setSaving: (saving: boolean) => void
}) {
  const [chosen, setChosen] = useState({ text: '', value: '' })
  const [isMissing, setIsMissing] = useState(false) // whether "Add" was clicked without choosing anything
  const [error, setError] = useState<ApiError>()
  const [added, setAdded] = useState('') // for screen readers, others see it in the table
  const form = useRef<HTMLFormElement>(null)
  const chooseText = `Choose ${nameOf(label)}`

  useEffect(() => focusField(form.current), [])
  // after saving, because "Add" lost the focus while it was disabled, unless the user has moved on to something else
  useEffect(() => {
    const focused = document.activeElement
    if (!saving && (focused === document.body || form.current?.contains(focused))) focusField(form.current)
  }, [saving])

  async function add(event: SubmitEvent) {
    event.preventDefault()
    setError(undefined)
    setAdded('')
    if (chosen.value === '') {
      setIsMissing(true)
      focusField(form.current)
      return
    }
    setSaving(true)
    try {
      await onAdd(chosen.value)
      setAdded(`${chosen.text} added`)
      setChosen({ text: '', value: '' })
    } catch (error) {
      if (!(error instanceof ApiError)) throw error
      setError(error)
    }
    setSaving(false)
  }

  function change(value: string, text: string) {
    setChosen({ text, value })
    setIsMissing(false)
  }

  return (
    <form ref={form} aria-label={`Add ${label.toLowerCase()}`} onSubmit={add}>
      <ChoiceField
        choices={choices}
        emptyText="Choose..."
        error={isMissing ? chooseText : undefined}
        given={given}
        label={label}
        notChosenText={chooseText}
        search={search}
        status={status}
        value={chosen.value}
        onChange={change}
      />
      <div className="actions">
        <button className="primary" disabled={saving}>Add</button>
        <button type="button" disabled={saving} onClick={onClose}>Close</button>
      </div>
      <p role="status" className="visually-hidden">{added}</p>
      {error && <ErrorMessage error={error} />}
    </form>
  )
}
