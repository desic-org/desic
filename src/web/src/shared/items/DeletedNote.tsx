import type { Person } from '../../api'
import { DateAndBy } from './DateAndBy'

// says at the top of the page of a deleted item that it is deleted, when and by whom; nothing for one that isn't
export function DeletedNote({ item: { deleted } }: { item: Pick<Person, 'deleted'> }) {
  return deleted && <p className="deleted-note">Deleted on <DateAndBy value={deleted} /></p>
}
