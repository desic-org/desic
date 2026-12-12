import { useState } from 'react'

export type EditingForm = 'person' | 'contact'

// which form is open, and which one was open last, so that the view can give the focus back to the button that opened it
export function useEditing() {
  const [editing, setEditing] = useState<EditingForm>()
  const [lastEdited, setLastEdited] = useState<EditingForm>()
  return {
    editing,
    lastEdited,
    open: (form: EditingForm) => {
      setEditing(form)
      setLastEdited(form)
    },
    close: () => setEditing(undefined),
  }
}
