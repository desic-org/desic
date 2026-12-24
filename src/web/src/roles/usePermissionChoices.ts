import { getUrl } from '../api'
import type { Choice } from '../shared/forms/choices'
import { listStatus } from '../shared/forms/listStatus'
import { useApi } from '../shared/useApi'

// the permissions to choose from, with what each one allows, except the ones that are already given; the api refuses the ones that the user doesn't have
export function usePermissionChoices(given: readonly string[]): { choices: Choice[]; status?: string } {
  const permissions = useApi(getUrl('/v1/permissions'))
  return {
    choices: (permissions.data?.items ?? []).filter(({ key }) => !given.includes(key)).map(({ description, key }) => ({ detail: description, text: key, value: key })),
    status: listStatus(permissions),
  }
}
