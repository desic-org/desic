import { useState, type SubmitEvent } from 'react'
import { TextField } from './TextField'

// searches a list by name when it is submitted; also follows a search text that changes without this form, e.g. by going back
export function SearchForm({ label, search, onSearch }: { label: string; search: string; onSearch: (search: string) => void }) {
  const [text, setText] = useState(search) // what was typed, only used after submitting it
  const [shownSearch, setShownSearch] = useState(search)
  if (shownSearch !== search) {
    setShownSearch(search)
    setText(search)
  }

  function submit(event: SubmitEvent) {
    event.preventDefault()
    onSearch(text.trim())
  }

  return (
    <form role="search" aria-label={label} onSubmit={submit}>
      <TextField label="Name contains" type="search" value={text} onChange={(event) => setText(event.target.value)} />
      <button>Search</button>
    </form>
  )
}
