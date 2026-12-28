import { useCallback, useEffect, useRef } from 'react'
import { useBlocker, type BlockerFunction } from 'react-router'
import { useSystemMode } from '../systemMode'

// asks before a page with something that isn't saved is left: on the page itself for a link and the back button, and with the text of the browser for closing or reloading the tab and for signing out
// place element where the question has to appear; call allowLeaving before the page itself opens another one, e.g. after saving, and nothing asks anymore
export function useLeaveQuestion(hasChanges: boolean) {
  const isAllowed = useRef(false) // not a state: the router only knows about that after the next render, and it asks about a step back even later
  const isDown = useSystemMode() === 'Down'
  // not when only the query changes, because the page stays then
  const shouldBlock: BlockerFunction = useCallback(({ currentLocation, nextLocation }) => hasChanges && !isAllowed.current && currentLocation.pathname !== nextLocation.pathname, [hasChanges])
  const blocker = useBlocker(shouldBlock)
  const isAsking = blocker.state === 'blocked' && hasChanges && !isDown
  const text = useRef<HTMLParagraphElement>(null)
  const previousFocus = useRef<Element>(null)

  // stays on the page without a question while it is hidden because the system is down, otherwise the question would appear once the system works again
  // the same when there is nothing to lose anymore, e.g. because it was saved while the question was shown
  useEffect(() => {
    if (blocker.state === 'blocked' && !isAsking) blocker.reset()
  }, [blocker, isAsking])

  useEffect(() => {
    if (!isAsking) return
    previousFocus.current = document.activeElement
    text.current?.focus()
  }, [isAsking])

  useEffect(() => {
    if (!hasChanges) return
    const ask = (event: BeforeUnloadEvent) => {
      if (!isAllowed.current) event.preventDefault()
    }
    window.addEventListener('beforeunload', ask)
    return () => window.removeEventListener('beforeunload', ask)
  }, [hasChanges])

  function stay() {
    blocker.reset?.()
    const previous = previousFocus.current
    if (previous instanceof HTMLElement && previous !== document.body && previous.isConnected) previous.focus()
    else document.querySelector('h1')?.focus()
  }

  return {
    allowLeaving: () => {
      isAllowed.current = true
    },
    element: isAsking && (
      <div className="changes-message">
        <p ref={text} tabIndex={-1}>You have changes that aren't saved. Leave this page?</p>
        <div className="actions">
          <button type="button" className="danger" onClick={() => blocker.proceed?.()}>Leave</button>
          <button type="button" onClick={stay}>Stay</button>
        </div>
      </div>
    ),
  }
}
