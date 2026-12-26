import { useEffect, useRef, useState } from 'react'
import { ApiError } from '../../api'
import { ErrorMessage } from '../ErrorMessage'

interface Question {
  buttonId: string // the id of the button that asks, which gets the focus back when the question is cancelled
  confirmLabel: string
  onConfirm: () => Promise<void> // an ApiError is shown below the question, which then stays
  returnTo?: string // the id of the element that gets the focus after it is done; the heading of the page when it is left out
  text: string
}

// a question on the page itself, before something that can't be undone or that takes access away; use one per page, so that it asks one thing at a time
// place element where the question has to appear; asking is the buttonId of the question that is shown, e.g. to hide that button in the meantime
export function useQuestion() {
  const [question, setQuestion] = useState<Question>()
  const [running, setRunning] = useState(false)
  const [error, setError] = useState<ApiError>()
  const text = useRef<HTMLParagraphElement>(null)
  const confirmButton = useRef<HTMLButtonElement>(null)
  const findNextFocus = useRef<() => HTMLElement | null>(undefined) // the element that gets the focus when the question is gone

  // the focus would fall back to the page when the element that had it is replaced or disabled
  useEffect(() => {
    if (question) text.current?.focus()
    else findNextFocus.current?.()?.focus()
    findNextFocus.current = undefined
  }, [question])
  useEffect(() => {
    if (error && !running) confirmButton.current?.focus()
  }, [error, running])

  function ask(next: Question) {
    if (running) return // its error would be shown with the wrong question
    setError(undefined)
    setQuestion(next)
  }

  function close(findFocus: () => HTMLElement | null) {
    findNextFocus.current = findFocus
    setError(undefined)
    setRunning(false)
    setQuestion(undefined)
  }

  async function confirm({ onConfirm, returnTo = '' }: Question) {
    setRunning(true)
    setError(undefined)
    try {
      await onConfirm()
      close(() => document.getElementById(returnTo) ?? document.querySelector('h1'))
    } catch (error) {
      if (!(error instanceof ApiError)) throw error
      setError(error)
      setRunning(false)
    }
  }

  return {
    ask,
    asking: question?.buttonId,
    element: question && (
      <div>
        <p ref={text} tabIndex={-1}>
          {question.text}
        </p>
        <div className="actions">
          <button className="danger" ref={confirmButton} disabled={running} onClick={() => confirm(question)}>
            {question.confirmLabel}
          </button>
          <button disabled={running} onClick={() => close(() => document.getElementById(question.buttonId) ?? document.querySelector('h1'))}>
            Cancel
          </button>
        </div>
        {error && <ErrorMessage error={error} />}
      </div>
    ),
  }
}
