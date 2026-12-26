import { use } from 'react'
import { LoadedSystemStatus } from '../shared/systemMode'

// above every page while the system is read-only; the message of who made it read-only follows when it is loaded
export function ReadOnlyBanner() {
  const { message } = use(LoadedSystemStatus)
  return (
    <p role="status" className="read-only">
      <strong>Read-only.</strong> You can look at everything, but not change anything at the moment.{message && ` ${message}`}
    </p>
  )
}
