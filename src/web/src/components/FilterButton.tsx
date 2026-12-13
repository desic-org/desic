import { useEffect, useId, useRef, useState, type SubmitEvent } from 'react'
import { activeFilters, parse, type Filter, type FilterValues } from '../filters'
import { focusFilterButton } from './focusFilterButton'
import { TextField } from './TextField'

interface Props {
  filters: readonly Filter[]
  name: string // of the items, e.g. people
  onApply: (values: FilterValues) => void
  values: FilterValues
}

// the filter button of a list, with the panel that it opens; the panel closes after applying, with Escape, and by clicking or going anywhere else
export function FilterButton({ filters, name, onApply, values }: Props) {
  const id = useId()
  const [isOpen, setIsOpen] = useState(false)
  const container = useRef<HTMLDivElement>(null)
  const activeCount = activeFilters(filters, values).length

  useEffect(() => {
    if (!isOpen) return
    const isInside = (event: Event) => !!container.current?.contains(event.target as Node)
    let pressedInside = false // selecting text by dragging can end outside, which is not a click elsewhere
    const press = (event: Event) => {
      pressedInside = isInside(event)
    }
    const close = (event: Event) => {
      if (!isInside(event) && !(event.type === 'click' && pressedInside)) setIsOpen(false)
    }
    // doesn't close on pointerdown: that can move the focus to the filter button, which scrolls to it, and the click would then miss what was clicked on
    const listeners = [['pointerdown', press], ['click', close], ['focusin', close]] as const
    listeners.forEach(([type, listener]) => document.addEventListener(type, listener))
    return () => listeners.forEach(([type, listener]) => document.removeEventListener(type, listener))
  }, [isOpen])

  return (
    <div ref={container} onKeyDown={(event) => event.key === 'Escape' && setIsOpen(false)}>
      {/* always has an aria-label, so that the word can be left out */}
      <button
        className="filter-button"
        aria-expanded={isOpen}
        aria-controls={isOpen ? id : undefined}
        aria-label={activeCount > 0 ? `Filter, ${activeCount} active` : 'Filter'}
        onClick={() => setIsOpen(!isOpen)}
      >
        <svg viewBox="0 0 16 16" aria-hidden="true"><path d="M1 4h14M4 8h8M6.5 12h3" /></svg>
        Filter
      </button>
      {isOpen && (
        <FilterPanel
          filters={filters}
          id={id}
          name={name}
          values={values}
          onApply={(values) => {
            setIsOpen(false)
            onApply(values)
          }}
        />
      )}
    </div>
  )
}

function FilterPanel({ filters, id, name, onApply, values }: Props & { id: string }) {
  const filter = filters[0]
  const field = useRef<HTMLDivElement>(null)
  useEffect(() => field.current?.querySelector('input')?.focus(), []) // only when the panel opens

  function submit(event: SubmitEvent<HTMLFormElement>) {
    event.preventDefault()
    onApply({ ...values, [filter.property]: parse(new FormData(event.currentTarget).get(filter.property) as string) })
  }

  // the tabIndex keeps the focus in the panel after a click on its padding, so that Escape still closes it
  return (
    <form id={id} ref={focusFilterButton} tabIndex={-1} role="search" aria-label={`Filter ${name}`} className="filters" onSubmit={submit}>
      <div ref={field} className="value">
        <FilterField filter={filter} value={values[filter.property] ?? ''} />
        <button>Apply</button>
      </div>
    </form>
  )
}

// also follows a value that changes while the panel is open, e.g. by going back
function FilterField({ filter, value }: { filter: Filter; value: string }) {
  const [text, setText] = useState(value) // what was typed, only used after applying it
  const [shownValue, setShownValue] = useState(value)
  if (shownValue !== value) {
    setShownValue(value)
    setText(value)
  }

  return <TextField label={filter.label} type="search" name={filter.property} value={text} onChange={(event) => setText(event.target.value)} />
}
