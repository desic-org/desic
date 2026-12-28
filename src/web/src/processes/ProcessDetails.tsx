import { useParams } from 'react-router'
import { getUrl } from '../api'
import { Breadcrumb } from '../shared/Breadcrumb'
import { DateTime } from '../shared/dates/DateTime'
import { Duration } from '../shared/dates/Duration'
import { ErrorMessage } from '../shared/ErrorMessage'
import { usePageState } from '../shared/forms/useFormPage'
import { CreatedAndModified } from '../shared/items/CreatedAndModified'
import { ItemId } from '../shared/items/ItemId'
import { PageHeading } from '../shared/PageHeading'
import { useApi } from '../shared/useApi'
import { processStatuses } from './processStatuses'

// one process, only to look at
export function ProcessDetails() {
  const id = useParams().id!
  const { listSearch } = usePageState()
  const { data: process, error, reload } = useApi(getUrl('/v1/processes/{id}', { path: { id } }))
  const name = process?.name ?? 'Process' // until it is loaded

  return (
    <section>
      <Breadcrumb items={[{ label: 'Processes', to: `/processes${listSearch ?? ''}` }]} current={name} />
      <PageHeading>{name}</PageHeading>
      {error && <ErrorMessage error={error} onRetry={reload} />}
      {process && (
        <dl>
          <dt>Status</dt>
          <dd>{processStatuses[process.status]}</dd>
          <dt>Started</dt>
          <dd>{process.startedOn && <DateTime value={process.startedOn} />}</dd>
          <dt>Ended</dt>
          <dd>{process.endedOn && <DateTime value={process.endedOn} />}</dd>
          <dt>Duration</dt>
          <dd>
            <Duration from={process.startedOn} to={process.endedOn} />
          </dd>
          {process.message && (
            <>
              <dt>Message</dt>
              <dd>{process.message}</dd>
            </>
          )}
          <CreatedAndModified item={process} />
          <ItemId id={process.id} />
        </dl>
      )}
    </section>
  )
}
