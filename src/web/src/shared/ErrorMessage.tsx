import type { ApiError } from '../api'
import { loginUrl } from './loginUrl'

// the retry button is removed when it works; the focus then moves to the heading of the page, unless the user has moved on to something else
function keepFocus(button: HTMLButtonElement) {
  return () => {
    if (document.activeElement === button) document.querySelector('h1')?.focus()
  }
}

// text: what went wrong, in front of the reason, when the page itself doesn't say it
export function ErrorMessage({ error, onRetry, text }: { error: ApiError; onRetry?: () => void; text?: string }) {
  const start = text && `${text} `
  if (error.status === 401) {
    return (
      <p role="alert">
        {start}Your session has ended. <a href={loginUrl(window.location)}>Sign in again</a>
      </p>
    )
  }
  const message = error.status === 412 ? 'Someone else changed this in the meantime. Reload to see their changes.' : error.message
  return (
    <p role="alert" className="error">
      {start}{message} {onRetry && (
        <button type="button" ref={keepFocus} onClick={onRetry}>
          {error.status === 412 ? 'Reload' : 'Try again'}
        </button>
      )}
    </p>
  )
}
