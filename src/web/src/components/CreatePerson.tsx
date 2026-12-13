import { useEffect, useRef, useState } from 'react'
import { postApi } from '../api'
import { PersonForm } from './PersonForm'

// a button that opens the form for a new person
export function CreatePerson({ onCreated }: { onCreated: (id: string) => void }) {
  const [open, setOpen] = useState(false)
  const addButton = useRef<HTMLButtonElement>(null)
  const restoreFocus = useRef(false)

  // the button that had the focus is gone while the form is open; without this the focus would fall back to the page
  useEffect(() => {
    if (!open && restoreFocus.current) {
      restoreFocus.current = false
      addButton.current?.focus()
    }
  }, [open])

  function close() {
    restoreFocus.current = true
    setOpen(false)
  }

  if (!open) return <button className="primary" ref={addButton} onClick={() => setOpen(true)}>Add person</button>

  return (
    <PersonForm
      name="Add person"
      providerDescription="From the identity provider"
      onSave={async (body) => {
        const person = await postApi('/v1/people', body)
        close()
        onCreated(person.id)
      }}
      onCancel={close}
    />
  )
}
