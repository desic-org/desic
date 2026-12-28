import { useParams } from 'react-router'
import { getUrl } from '../api'
import { Breadcrumb } from '../shared/Breadcrumb'
import { ErrorMessage } from '../shared/ErrorMessage'
import { usePageState } from '../shared/forms/useFormPage'
import { ItemId } from '../shared/items/ItemId'
import { PageHeading } from '../shared/PageHeading'
import { useApi } from '../shared/useApi'

// one entity type, only to look at
export function EntityTypeDetails() {
  const id = useParams().id!
  const { listSearch } = usePageState()
  const { data: entityType, error, reload } = useApi(getUrl('/v1/entity-types/{id}', { path: { id } }))
  const name = entityType?.name ?? 'Entity type' // until it is loaded

  return (
    <section>
      <Breadcrumb items={[{ label: 'Entity types', to: `/entity-types${listSearch ?? ''}` }]} current={name} />
      <PageHeading>{name}</PageHeading>
      {error && <ErrorMessage error={error} onRetry={reload} />}
      {entityType && (
        <dl>
          <dt>Key</dt>
          <dd>{entityType.key}</dd>
          <dt>Name</dt>
          <dd>{entityType.name}</dd>
          <ItemId id={entityType.id} />
        </dl>
      )}
    </section>
  )
}
