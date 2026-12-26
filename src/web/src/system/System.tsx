import { use } from 'react'
import { ErrorMessage } from '../shared/ErrorMessage'
import { DateAndBy } from '../shared/items/DateAndBy'
import { PageHeading } from '../shared/PageHeading'
import { LoadedSystemStatus } from '../shared/systemMode'
import { SystemModeForm } from './SystemModeForm'

// the mode of the system, for who may change it
export function System() {
  const { error, reload, status } = use(LoadedSystemStatus)

  return (
    <section>
      <PageHeading>System</PageHeading>
      {!status && !error && <p>Loading...</p>}
      {error && <ErrorMessage error={error} onRetry={reload} />}
      {status && (
        <>
          {/* the key starts the form anew when someone changed the status, so that it never saves an old choice */}
          <SystemModeForm
            key={JSON.stringify([status.mode, status.minimumMode, status.message])}
            status={status}
            onSaved={() => {
              reload()
              document.querySelector('h1')?.focus()
            }}
          />
          {status.modified && (
            <dl>
              <dt>Last changed</dt>
              <dd>
                <DateAndBy value={status.modified} />
              </dd>
            </dl>
          )}
        </>
      )}
    </section>
  )
}
