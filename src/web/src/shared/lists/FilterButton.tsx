import { useEffect, useId, useRef, useState, type SubmitEvent } from 'react'
import { ChoiceField } from '../forms/ChoiceField'
import { nameOf } from '../forms/fieldProblems'
import { SelectField } from '../forms/SelectField'
import { TextField } from '../forms/TextField'
import { DateTimeField } from './DateTimeField'
import { activeFilters, maxNumber, parse, type Filter, type FilterValues, type ItemFilter } from './filters'
import { focusFilterButton } from './focusFilterButton'
import { useItemName } from './useItemName'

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
    const isInside = (event: Event) => event.composedPath().includes(container.current!) // also when the click removed what was clicked on, e.g. a suggestion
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
    <div ref={container} onKeyDown={(event) => event.key === 'Escape' && !event.nativeEvent.isComposing && setIsOpen(false)}>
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

// one filter at a time: which one, and its value; the others stay as they are
function FilterPanel({ filters, id, name, onApply, values }: Props & { id: string }) {
  const [property, setProperty] = useState(filters[0].property)
  const filter = filters.find((x) => x.property === property)!
  const field = useRef<HTMLDivElement>(null)
  useEffect(() => field.current?.querySelector<HTMLElement>('input, select')?.focus(), []) // only when the panel opens

  function submit(event: SubmitEvent<HTMLFormElement>) {
    event.preventDefault()
    const texts = new FormData(event.currentTarget).getAll(property) as string[] // a day and its time have the same name; the time is empty when nobody chose one, and missing without a day
    onApply({ ...values, [property]: parse(filter, texts.filter(Boolean).join('T')) })
  }

  // the tabIndex keeps the focus in the panel after a click on its padding, so that Escape still closes it
  return (
    <form id={id} ref={focusFilterButton} tabIndex={-1} role="search" aria-label={`Filter ${name}`} className="filters" onSubmit={submit}>
      {filters.length > 1 && <SelectField label="Filter by" value={property} onChange={setProperty} choices={filters.map((x) => [x.property, x.label])} />}
      <div ref={field} className="value">
        <FilterField key={property} filter={filter} value={String(values[property] ?? '')} />
        <button>Apply</button>
      </div>
    </form>
  )
}

const yesNo = [['', 'Any'], ['true', 'Yes'], ['false', 'No']] as const

// also follows a value that changes while the panel is open, e.g. by going back
function FilterField({ filter, value }: { filter: Filter; value: string }) {
  const { kind, label, property } = filter
  const [text, setText] = useState(value) // what was typed or chosen, only used after applying it
  const [shownValue, setShownValue] = useState(value)
  if (shownValue !== value) {
    setShownValue(value)
    setText(value)
  }

  if (kind === 'item') return <ItemField filter={filter} appliedId={value} value={text} onChange={setText} />
  if (kind === 'choice') return <SelectField label={label} name={property} value={text} onChange={setText} choices={[['', filter.offText], ...filter.choices]} />
  if (kind === 'yesNo') return <SelectField label={label} name={property} value={text} onChange={setText} choices={yesNo} />
  if (kind === 'dateTime') return <DateTimeField key={value} label={label} name={property} value={value} />
  const inputProps = kind === 'number' ? { max: maxNumber, min: 0, type: 'number' } : { type: 'search' }
  return <TextField label={label} {...inputProps} name={property} value={text} onChange={setText} />
}

const maxItems = 5 // the best matches: typing more of the name finds the others

// appliedId: the one in the address, whose name isn't known yet; a text for which nothing was chosen can't be applied
function ItemField({ appliedId, filter: { label, property, search }, onChange, value }: { appliedId: string; filter: ItemFilter; onChange: (value: string) => void; value: string }) {
  const appliedName = useItemName(search, appliedId || undefined)
  return (
    <ChoiceField
      emptyText="Any"
      label={label}
      name={property}
      notChosenText={`Choose ${nameOf(label)}`}
      search={{ ...search, count: maxItems }}
      value={value}
      valueText={appliedName}
      onChange={onChange}
    />
  )
}
