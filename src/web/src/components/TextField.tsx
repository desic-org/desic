import { useEffect, useId, useLayoutEffect, useRef, useState, type ChangeEvent, type ComponentProps, type FormEvent, type RefObject } from 'react'
import { flushSync } from 'react-dom'
import { afterClick } from '../afterClick'
import { findProblem, nameOf, type FieldProblem, type FieldRules } from '../fieldProblems'
import { useErrorUntilChanged } from '../useErrorUntilChanged'

interface Props extends Omit<ComponentProps<'input'>, 'onChange' | 'pattern' | 'value'> {
  check?: (text: string) => FieldProblem | undefined // what the rules can't say, for a text that isn't empty
  description?: string
  error?: string // of the api
  group?: RefObject<HTMLElement | null> // what has to be left before the text is checked, when the field belongs to others
  label: string
  onChange: (text: string, event?: ChangeEvent<HTMLInputElement>) => void // without an event when the spaces at the start and the end are removed
  patternText?: string // what a text that doesn't match the pattern of the rules has to look like, after the label
  rules?: FieldRules
  sent?: string // what is sent for the text, when that is something else
  value: string
}

// an input with its label, an optional description and its error message, linked so that screen readers read them together; the other properties are those of the input
// a required field gets an asterisk, except when it is read-only: then there is nothing to fill in; explain it once per form with RequiredNote
// it checks its own text: while typing only for what typing more can't solve, after leaving it for everything; the browser doesn't submit a form while there is a problem
export function TextField({ check, description, error, group, label, onChange, patternText, required, rules, sent, value, ...inputProps }: Props) {
  const id = useId()
  const errorId = `${id}-error`
  const descriptionId = `${id}-description`
  const isRequired = required && !inputProps.readOnly
  const field = useRef<HTMLDivElement>(null)
  const input = useRef<HTMLInputElement>(null)
  const wasTyped = useRef(false)
  const [isComposing, setIsComposing] = useState(false) // a text that an input method is still making, e.g. for Japanese
  const [shownKind, setShownKind] = useState<string>() // of the problem that is shown, until it is solved

  const text = value.trim()
  const sentText = sent ?? text
  const [savedText] = useState(sentText)
  const apiError = useErrorUntilChanged(error, sentText)
  const problem = getProblem()

  function getProblem(): FieldProblem | undefined {
    if (text === '') return isRequired ? { kind: 'empty', text: `Enter ${nameOf(label)}` } : undefined
    if (sentText === savedText) return undefined // a saved value never stops someone from changing something else, nor does one that is read-only
    return (rules && findProblem(label, text, rules, patternText)) ?? check?.(text)
  }

  if (problem?.isFinal && !isComposing) {
    if (shownKind !== problem.kind) setShownKind(problem.kind)
  } else if (shownKind !== undefined && shownKind !== problem?.kind) setShownKind(undefined)
  const shownError = (problem && problem.kind === shownKind ? problem.text : undefined) ?? apiError

  useLayoutEffect(() => input.current!.setCustomValidity(problem?.text ?? ''))

  function trim() {
    if (text !== value && !inputProps.readOnly) onChange(text)
  }

  function leave() {
    if (problem && (problem.kind !== 'empty' || wasTyped.current)) setShownKind(problem.kind)
  }

  const latest = useRef({ leave, trim })
  useLayoutEffect(() => {
    latest.current = { leave, trim }
  })
  useEffect(() => {
    const element = group?.current ?? field.current!
    const form = input.current!.form
    // the focus can also still be there: after going to another window, or to another part of the group
    const handleBlur = () => afterClick(() => !element.contains(document.activeElement) && latest.current.leave())
    // also without leaving the field (Enter), and before the form reads the text: in Firefox a change on leaving the field can come too late for that
    const handleSubmit = () => flushSync(() => latest.current.trim())
    element.addEventListener('focusout', handleBlur)
    form?.addEventListener('submit', handleSubmit)
    return () => {
      element.removeEventListener('focusout', handleBlur)
      form?.removeEventListener('submit', handleSubmit)
    }
  }, [group])

  // the form is submitted while there is a problem; only then the focus moves, to the first field with an error, also one of the api
  function refuse(event: FormEvent<HTMLInputElement>) {
    if (!problem) return // the browser's own, e.g. a number below its minimum
    event.preventDefault() // the message of the browser
    flushSync(() => setShownKind(problem.kind)) // the error is there when the focus arrives, for a screen reader
    event.currentTarget.form?.querySelector<HTMLElement>('input:invalid, [aria-invalid="true"]')?.focus()
  }

  return (
    <div className="field" ref={field} onCompositionStart={() => setIsComposing(true)} onCompositionEnd={() => setIsComposing(false)}>
      <label htmlFor={id} className={isRequired ? 'required' : undefined}>{label}</label>
      <input
        {...inputProps}
        id={id}
        ref={input}
        value={value}
        required={isRequired}
        aria-describedby={[description && descriptionId, shownError && errorId].filter(Boolean).join(' ') || undefined}
        aria-invalid={!!shownError}
        onBlur={(event) => {
          if (document.activeElement !== event.target) trim() // not when going to another window: the text may not be complete
          inputProps.onBlur?.(event)
        }}
        onChange={(event) => {
          wasTyped.current = true
          onChange(event.target.value, event)
        }}
        onInvalid={refuse}
      />
      {description && <p id={descriptionId} className="description">{description}</p>}
      {shownError && <p id={errorId} role="alert" className="error">{shownError}</p>}
    </div>
  )
}
