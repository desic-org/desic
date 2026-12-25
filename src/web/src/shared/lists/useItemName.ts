import { getItemUrl } from '../../api'
import type { ItemSearch } from '../forms/useChoiceSearch'
import { useApi } from '../useApi'

// the name of an item that a list is filtered by, since the address only has its id; nothing is loaded without an id
// a name only counts for its own id: useApi keeps the previous answer until the next one is there, e.g. after going back from one role to another
export function useItemName({ path, text }: ItemSearch, id: string | undefined): string {
  const { data, error, isCurrent } = useApi(id === undefined ? undefined : getItemUrl(`${path}/{id}`, id, false))
  if (!isCurrent || (!data && !error)) return '...'
  if (error?.status === 404) return 'not found' // also when it was deleted; the list is empty then
  const name = (data as Record<string, unknown> | undefined)?.[text]
  return typeof name === 'string' ? name : 'name unknown' // the list can still be right
}
