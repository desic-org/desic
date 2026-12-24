import { getUrl } from '../api'
import { Breadcrumb } from '../shared/Breadcrumb'
import { ErrorMessage } from '../shared/ErrorMessage'
import { PageHeading } from '../shared/PageHeading'
import { useApi } from '../shared/useApi'
import { AccessTables } from '../users/AccessTables'

// what the signed-in user can do and why; never has buttons to change it, also not for who may (that is on the page about a user)
export function MyAccess() {
  const { data: access, error, reload } = useApi(getUrl('/v1/me/access'))

  return (
    <section>
      <Breadcrumb items={[{ label: 'Profile', to: '/profile' }]} current="Access" />
      <PageHeading>Your access</PageHeading>
      {error && <ErrorMessage error={error} onRetry={reload} />}
      {access && <AccessTables access={access} />}
    </section>
  )
}
