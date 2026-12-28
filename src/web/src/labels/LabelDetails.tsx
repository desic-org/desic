import { useParams } from 'react-router'
import { getUrl } from '../api'
import { Breadcrumb } from '../shared/Breadcrumb'
import { ErrorMessage } from '../shared/ErrorMessage'
import { usePageState } from '../shared/forms/useFormPage'
import { CreatedAndModified } from '../shared/items/CreatedAndModified'
import { ItemId } from '../shared/items/ItemId'
import { PageHeading } from '../shared/PageHeading'
import { useApi } from '../shared/useApi'

// one label, only to look at
export function LabelDetails() {
  const id = useParams().id!
  const { listSearch } = usePageState()
  const { data: label, error, reload } = useApi(getUrl('/v1/labels/{id}', { path: { id } }))
  const name = label?.name ?? 'Label' // until it is loaded

  return (
    <section>
      <Breadcrumb items={[{ label: 'Labels', to: `/labels${listSearch ?? ''}` }]} current={name} />
      <PageHeading>{name}</PageHeading>
      {error && <ErrorMessage error={error} onRetry={reload} />}
      {label && (
        <dl>
          <dt>Name</dt>
          <dd>{label.name}</dd>
          <CreatedAndModified item={label} />
          <ItemId id={label.id} />
        </dl>
      )}
    </section>
  )
}
