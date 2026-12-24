import { getUrl } from '../api'
import type { Choice } from '../shared/forms/choices'
import { listStatus } from '../shared/forms/listStatus'
import { useApi } from '../shared/useApi'

// the permissions to choose from, with what each one allows; the api refuses the ones that the user doesn't have
export function usePermissionChoices(): { choices: Choice[]; status?: string } {
  const permissions = useApi(getUrl('/v1/permissions'))
  return {
    choices: (permissions.data?.items ?? []).map(({ description, key }) => ({ detail: description, text: key, value: key })),
    status: listStatus(permissions),
  }
}
