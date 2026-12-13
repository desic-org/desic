import { useState, type SubmitEvent } from 'react'
import { parse, type Filter } from '../filters'
import { TextField } from './TextField'

// filters a list by a text when it is submitted; also follows a text that changes without this form, e.g. by going back
export function SearchForm({ filter, label, search = '', onSearch }: { filter: Filter; label: string; search?: string; onSearch: (search?: string) => void }) {
  const [text, setText] = useState(search) // what was typed, only used after submitting it
  const [shownSearch, setShownSearch] = useState(search)
  if (shownSearch !== search) {
    setShownSearch(search)
    setText(search)
  }

  function submit(event: SubmitEvent) {
    event.preventDefault()
    onSearch(parse(text))
  }

  return (
    <form role="search" aria-label={label} onSubmit={submit}>
      <TextField label={filter.label} type="search" value={text} onChange={(event) => setText(event.target.value)} />
      <button>Search</button>
    </form>
  )
}
