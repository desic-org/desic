import { useEffect, useRef, type ReactNode } from 'react'
import { ErrorMessage } from '../ErrorMessage'
import type { useSaveMarks } from './useSaveMarks'

// what isn't saved yet, with the buttons for all of it; place it at the end of the page, also when nothing is marked: a screen reader only announces what changes in something that was already there
// it stays at the bottom of the window while something is marked
export function ChangesBar({ counts, isWaiting = false, note, onUndoAll, question, saving }: {
  counts: string[] // one part per kind of change, see countMarks
  isWaiting?: boolean // whether something that was chosen still has to be loaded before it is marked
  note?: ReactNode
  onUndoAll: () => void
  question: ReactNode // the one of useLeaveQuestion
  saving: ReturnType<typeof useSaveMarks>
}) {
  const { canSave, isBusy, outcome, save } = saving
  const area = useRef<HTMLDivElement>(null)
  const message = useRef<HTMLParagraphElement>(null)
  const saveButton = useRef<HTMLButtonElement>(null)
  const isShown = counts.length > 0

  // the bar can appear over the row that was just marked, which has the focus
  useEffect(() => {
    if (isShown) document.activeElement?.scrollIntoView?.({ block: 'nearest' }) // jsdom doesn't have it
  }, [isShown])

  // "Save" loses the focus while it is disabled, or when it is gone; not when the user has moved on to something else
  useEffect(() => {
    const focused = document.activeElement
    if (!outcome || (focused !== document.body && !area.current?.contains(focused))) return
    if (outcome === 'saved') document.querySelector('h1')?.focus()
    else if (!isBusy) ('error' in outcome ? saveButton : message).current?.focus()
  }, [isBusy, outcome])

  return (
    <div ref={area} className={isShown ? 'changes' : undefined}>
      {question}
      {typeof outcome === 'object' && 'message' in outcome && <p ref={message} role="alert" tabIndex={-1} className="changes-message">{outcome.message}</p>}
      <div className={isShown ? 'changes-bar' : 'visually-hidden'}>
        <p role="status">{isShown ? <><strong>Not saved yet:</strong> {counts.join(', ')}</> : outcome === 'saved' ? 'Saved' : ''}</p>
        {isShown && (
          <>
            {note && <p>{note}</p>}
            {typeof outcome === 'object' && 'error' in outcome && <ErrorMessage error={outcome.error} hasMarks />}
            <div className="actions">
              <button type="button" className="primary" ref={saveButton} disabled={isBusy || isWaiting || !canSave} onClick={save}>Save</button>
              <button
                type="button"
                disabled={isBusy}
                onClick={() => {
                  saving.setOutcome(undefined)
                  onUndoAll()
                  document.querySelector('h1')?.focus()
                }}
              >
                Undo all
              </button>
            </div>
          </>
        )}
      </div>
    </div>
  )
}
