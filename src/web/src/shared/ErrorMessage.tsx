import { problemTypes, type ApiError } from '../api'
import { loginUrl } from './loginUrl'

// the retry button is removed when it works; the focus then moves to the heading of the page, unless the user has moved on to something else
function keepFocus(button: HTMLButtonElement) {
  return () => {
    if (document.activeElement === button) document.querySelector('h1')?.focus()
  }
}

function getMessage(error: ApiError, isForm?: boolean, hasMarks?: boolean) {
  if (error.type === problemTypes.down) return isForm || hasMarks ? `Not saved: the site was down for maintenance. ${isForm ? 'What you typed is' : 'Your changes are'} still here.` : 'The site was down for maintenance.' // it is only visible afterwards
  if (error.type === problemTypes.readOnly) return `Not saved: the site is read-only at the moment.${isForm ? ' What you typed stays here, so you can save it later.' : hasMarks ? ' Your changes stay here, so you can save them later.' : ''}`
  return error.status === 412 ? 'Someone else changed this in the meantime. Reload to see their changes.' : error.message
}

// isForm: for a form with text, which has to say that what was typed isn't lost when the system refuses every change
// hasMarks: the same for a page with changes that are only marked (useSaveMarks)
// text: what went wrong, in front of the reason, when the page itself doesn't say it
export function ErrorMessage({ error, hasMarks, isForm, onRetry, text }: { error: ApiError; hasMarks?: boolean; isForm?: boolean; onRetry?: () => void; text?: string }) {
  const start = text && `${text} `
  if (error.status === 401) {
    return (
      <p role="alert">
        {start}Your session has ended. <a href={loginUrl(window.location)}>Sign in again</a>
      </p>
    )
  }
  return (
    <p role="alert" className="error">
      {start}{getMessage(error, isForm, hasMarks)} {onRetry && (
        <button type="button" ref={keepFocus} onClick={onRetry}>
          {error.status === 412 ? 'Reload' : 'Try again'}
        </button>
      )}
    </p>
  )
}
