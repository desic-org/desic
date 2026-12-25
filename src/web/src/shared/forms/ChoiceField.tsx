import { useEffect, useId, useLayoutEffect, useRef, useState, type FormEvent, type KeyboardEvent } from 'react'
import { flushSync } from 'react-dom'
import { searchChoices, type Choice } from './choices'
import { useChoiceSearch, type ChoiceSearch } from './useChoiceSearch'
import { useErrorUntilChanged } from './useErrorUntilChanged'

interface Props {
  choices?: readonly Choice[]
  'data-row'?: number // of the text field, to find it for the focus
  emptyText: string // of the first entry, which is for no value
  error?: string // of the api
  given?: readonly string[] // the values of entries that are shown, but can't be chosen, because there is nothing to add
  label: string
  name?: string // for a form that reads its fields: that of a hidden field with the value, since the text field only has its text
  notChosenText?: string // for a form that uses the value right after typing: what it says when nothing was chosen for the text, instead of using the earlier value
  onChange: (value: string, text: string) => void
  search?: ChoiceSearch & { count: number } // instead of choices: the api searches while typing, and at most count entries are shown
  status?: string // shown instead of the entries, e.g. while they are loaded
  value: string
  valueText?: string // of a value that wasn't chosen here, e.g. one of an address, for a list that doesn't have it (yet)
}

const pageSize = 8 // entries that Page Up and Page Down move by
const more: Choice = { text: 'There are more, type to find them', value: 'more' } // the last line, which can't be chosen

// choosing an entry closes the list, so the second click of a double click would be for what was under it, e.g. "Add", or the link of another item
function ignoreDoubleClick() {
  const types = ['mousedown', 'click'] as const // mousedown would move the focus there
  const handle = (event: MouseEvent) => {
    if (event.detail > 1) {
      event.preventDefault()
      event.stopPropagation()
    } else types.forEach((type) => window.removeEventListener(type, handle, true))
  }
  types.forEach((type) => window.addEventListener(type, handle, true))
}

// a text field to search in a long list; only an entry of the list can be chosen, and leaving the field without choosing keeps the value
// with notChosenText it also keeps the text then, and the form can't be submitted until something is chosen for it, or it is emptied (which means no value), or Escape
// the combobox pattern of the W3C: the focus stays in the text field, and aria-activedescendant says which entry is active
export function ChoiceField({ choices = [], 'data-row': dataRow, emptyText, error: apiError, given, label, name, notChosenText, onChange, search, status: choicesStatus, value, valueText }: Props) {
  const id = useId()
  const currentApiError = useErrorUntilChanged(apiError, value)
  const input = useRef<HTMLInputElement>(null)
  const list = useRef<HTMLUListElement>(null)
  const [typed, setTyped] = useState<string>() // undefined until something is typed
  const [isOpen, setIsOpen] = useState(false)
  const [active, setActive] = useState<string>() // the value of an entry, undefined for the first one that is found
  const [chosen, setChosen] = useState<Choice>() // the api doesn't return it for every text
  const [isRefused, setIsRefused] = useState(false) // whether the form was submitted without choosing something for the text

  const empty: Choice = { text: emptyText, value: '' }
  const text = typed?.trim() ?? ''
  const found = useChoiceSearch(search, search?.count ?? 0, isOpen ? text : undefined)
  const status = search ? found.status : choicesStatus
  const shown = !isOpen || status ? [] : getShown()
  const index = active === undefined && shown.length > 0 ? 0 : shown.findIndex((x) => x.value === active)
  const currentText = value === '' ? emptyText : (choices.find((x) => x.value === value) ?? (chosen?.value === value ? chosen : undefined))?.text ?? valueText ?? value
  const isNotChosen = notChosenText !== undefined && text !== ''
  const error = isRefused && isNotChosen ? notChosenText : currentApiError

  function getShown(): readonly Choice[] {
    if (!search) return text ? searchChoices(choices, text) : [empty, ...choices]
    return [...(text ? [] : [empty]), ...found.choices, ...(found.hasMore ? [more] : [])] // as the api found them, in its order
  }

  // typing replaces the text of the value, also when that changes while the field has the focus: after choosing an entry, or when the form has used the value
  const shownText = typed === undefined ? currentText : undefined
  useLayoutEffect(() => {
    if (shownText !== undefined && document.activeElement === input.current) input.current?.select()
  }, [shownText])

  useLayoutEffect(() => input.current!.setCustomValidity(isNotChosen ? notChosenText : ''))

  useEffect(() => {
    if (isOpen) list.current?.querySelector('[data-active]')?.scrollIntoView?.({ block: 'nearest' })
  }, [isOpen, active, index, typed]) // the index also changes when the entries are loaded while the list is open

  function open() {
    if (isOpen) return
    setIsOpen(true)
    setActive(text ? undefined : value)
  }

  function close() {
    setIsOpen(false)
    setTyped(undefined)
    setIsRefused(false)
  }

  function leave() {
    if (isNotChosen) setIsOpen(false)
    else if (notChosenText !== undefined && typed !== undefined) choose(empty)
    else close()
  }

  const isGiven = (choice: Choice) => !!given?.includes(choice.value)
  const canChoose = (choice: Choice) => choice !== more && !isGiven(choice)

  function choose(choice: Choice) {
    if (!canChoose(choice)) return
    setChosen(choice)
    onChange(choice.value, choice.text)
    close()
  }

  function clickEntry(choice: Choice) {
    choose(choice)
    ignoreDoubleClick()
  }

  // the form is submitted while nothing is chosen for the text
  function refuse(event: FormEvent<HTMLInputElement>) {
    if (!isNotChosen) return
    event.preventDefault() // the message of the browser
    flushSync(() => setIsRefused(true)) // the error is there when the focus arrives, for a screen reader
    event.currentTarget.form?.querySelector<HTMLElement>('input:invalid')?.focus()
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
    } else if (event.key === 'Escape') {
      if (isOpen) event.stopPropagation() // first closes the list, and only the next time what the field is in, e.g. the panel of the filters
      close() // also forgets a text for which nothing was chosen
    }
  }

  return (
    <div className="field choice">
      <label htmlFor={id}>{label}</label>
      <div className="choice-input">
        <input
          id={id}
          ref={input}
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
          maxLength={search?.maxLength}
          value={typed ?? currentText}
          onBlur={leave}
          onChange={(event) => {
            setTyped(event.target.value)
            setIsOpen(true)
            setActive(undefined)
            setIsRefused(false)
          }}
          onClick={(event) => {
            if (!isOpen) event.currentTarget.select() // also when the field already had the focus
            open()
          }}
          onFocus={(event) => event.target.select()}
          onInvalid={refuse}
          onKeyDown={handleKey}
          onMouseUp={(event) => !isOpen && event.preventDefault()} // keeps the text selected in Safari
        />
        {name && <input type="hidden" name={name} value={value} />}
        <svg viewBox="0 0 16 16" aria-hidden="true"><path d="M4 6l4 4 4-4" /></svg>
        {isOpen && (
          // the mouse doesn't take the focus from the text field, which would close the list before the click; without tabIndex Tab goes to the list, since it scrolls
          <ul id={`${id}-list`} ref={list} role="listbox" tabIndex={-1} aria-label={`${label} choices`} onMouseDown={(event) => event.preventDefault()}>
            {shown.map((x, i) => (
              <li key={x.value} id={`${id}-${i}`} role="option" aria-disabled={!canChoose(x) || undefined} aria-selected={x.value === value} data-active={i === index || undefined} onClick={() => clickEntry(x)}>
                {x.text}
                {x.detail && <small>{x.detail}</small>}
                {isGiven(x) && <small>Already given</small>}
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
