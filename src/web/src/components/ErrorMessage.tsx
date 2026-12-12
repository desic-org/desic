import type { ApiError } from '../api'
import { loginUrl } from './loginUrl'

export function ErrorMessage({ error, onRetry }: { error: ApiError; onRetry?: () => void }) {
  if (error.status === 401) {
    return (
      <p role="alert">
        Your session has ended. <a href={loginUrl(window.location)}>Sign in again</a>
      </p>
    )
  }
  const message = error.status === 412 ? 'Someone else changed this in the meantime. Reload to see their changes.' : error.message
  return (
    <p role="alert" className="error">
      {message} {onRetry && (
        <button type="button" onClick={onRetry}>
          {error.status === 412 ? 'Reload' : 'Try again'}
        </button>
      )}
    </p>
  )
}
