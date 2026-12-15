import { useEffect, useId, useRef, useState, type KeyboardEvent } from 'react'
import { searchChoices, type Choice } from '../choices'
import { useErrorUntilChanged } from '../useErrorUntilChanged'

interface Props {
  choices: readonly Choice[]
  'data-row'?: number // of the text field, to find it for the focus
  emptyText: string // of the first entry, which is for no value
  error?: string // of the api
  label: string
  onChange: (value: string) => void
  status?: string // shown instead of the entries, e.g. while they are loaded
  value: string
}

const pageSize = 8 // entries that Page Up and Page Down move by

// a text field to search in a long list; only an entry of the list can be chosen, and leaving the field without choosing keeps the value
// the combobox pattern of the W3C: the focus stays in the text field, and aria-activedescendant says which entry is active
export function ChoiceField({ choices, 'data-row': dataRow, emptyText, error: apiError, label, onChange, status, value }: Props) {
  const id = useId()
  const error = useErrorUntilChanged(apiError, value)
  const list = useRef<HTMLUListElement>(null)
  const [typed, setTyped] = useState<string>() // undefined until something is typed
  const [isOpen, setIsOpen] = useState(false)
  const [active, setActive] = useState<string>() // the value of an entry, undefined for the first one that is found

  const empty: Choice = { text: emptyText, value: '' }
  const all = [empty, ...choices]
  const shown = !isOpen || status ? [] : typed?.trim() ? searchChoices(choices, typed) : all
  const index = active === undefined && shown.length > 0 ? 0 : shown.findIndex((x) => x.value === active)
  const currentText = value === '' ? emptyText : (choices.find((x) => x.value === value)?.text ?? value)

  useEffect(() => {
    if (isOpen) list.current?.querySelector('[data-active]')?.scrollIntoView?.({ block: 'nearest' })
  }, [isOpen, active, index, typed]) // the index also changes when the entries are loaded while the list is open

  function open() {
    if (isOpen) return
    setIsOpen(true)
    setActive(value)
  }

  function close() {
    setIsOpen(false)
    setTyped(undefined)
  }

  function choose(choice: Choice) {
    onChange(choice.value)
    close()
  }

  function handleKey(event: KeyboardEvent) {
    if (event.nativeEvent.isComposing) return // the key is for the window of the input method, e.g. for Japanese
    const moves: Record<string, number> = { ArrowDown: index + 1, ArrowUp: index < 0 ? shown.length - 1 : index - 1, PageDown: index + pageSize, PageUp: index - pageSize }
    if (event.key in moves) {
      event.preventDefault()
      if (isOpen) setActive(shown[Math.min(Math.max(moves[event.key], 0), shown.length - 1)]?.value ?? active)
      else open()
    } else if (isOpen && event.key === 'Enter') {
      event.preventDefault() // doesn't save the form
      if (shown[index]) choose(shown[index])
    } else if (isOpen && event.key === 'Escape') {
      close()
    }
  }

  return (
    <div className="field choice">
      <label htmlFor={id}>{label}</label>
      <div className="choice-input">
        <input
          id={id}
          role="combobox"
          data-row={dataRow}
          autoComplete="off"
          spellCheck={false}
          aria-activedescendant={index >= 0 ? `${id}-${index}` : isOpen && shown.length === 0 ? `${id}-message` : undefined}
          aria-autocomplete="list"
          aria-controls={isOpen ? `${id}-list` : undefined}
          aria-describedby={error ? `${id}-error` : undefined}
          aria-expanded={isOpen}
          aria-invalid={!!error}
          value={typed ?? currentText}
          onBlur={close}
          onChange={(event) => {
            setTyped(event.target.value)
            setIsOpen(true)
            setActive(undefined)
          }}
          onClick={(event) => {
            if (!isOpen) event.currentTarget.select() // also when the field already had the focus
            open()
          }}
          onFocus={(event) => event.target.select()}
          onKeyDown={handleKey}
          onMouseUp={(event) => !isOpen && event.preventDefault()} // keeps the text selected in Safari
        />
        <svg viewBox="0 0 16 16" aria-hidden="true"><path d="M4 6l4 4 4-4" /></svg>
        {isOpen && (
          // the mouse doesn't take the focus from the text field, which would close the list before the click; without tabIndex Tab goes to the list, since it scrolls
          <ul id={`${id}-list`} ref={list} role="listbox" tabIndex={-1} aria-label={`${label} choices`} onMouseDown={(event) => event.preventDefault()}>
            {shown.map((x, i) => (
              <li key={x.value} id={`${id}-${i}`} role="option" aria-selected={x.value === value} data-active={i === index || undefined} onClick={() => choose(x)}>
                {x.text}
                {x.detail && <small>{x.detail}</small>}
              </li>
            ))}
            {shown.length === 0 && <li id={`${id}-message`} role="option" aria-disabled="true" aria-selected="false">{status ?? 'Nothing found'}</li>}
          </ul>
        )}
      </div>
      {error && <p id={`${id}-error`} role="alert" className="error">{error}</p>}
    </div>
  )
}
