import { useState } from 'react'
import { getItemUrl, type ItemPath } from '../../api'
import { useApi } from '../useApi'

// loads the item of a page like useApi, and also a deleted one for a user who may see it
// that one is asked for separately, and only when there is no other: the api logs every request for deleted items, and refuses it without the permission
export function useItem<P extends ItemPath>(path: P, id: string, canReadDeleted: boolean) {
  const [deletedId, setDeletedId] = useState<string>() // of the item that wasn't found, so that another one is asked for as usual
  const onlyDeleted = deletedId === id
  const result = useApi(getItemUrl(path, id, onlyDeleted))
  const error = result.isCurrent ? result.error : undefined // not the one of another item, nor that there is no such item while it still asks for a deleted one
  if (!onlyDeleted && canReadDeleted && error?.status === 404) setDeletedId(id)
  return { ...result, error }
}
