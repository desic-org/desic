import type { Person } from '../../api'
import { DateAndBy } from './DateAndBy'

// the last rows of the <dl> on the page of an item
export function CreatedAndModified({ item }: { item: Pick<Person, 'created' | 'modified'> }) {
  return (
    <>
      <dt>Created</dt>
      <dd>
        <DateAndBy value={item.created} />
      </dd>
      <dt>Modified</dt>
      <dd>
        <DateAndBy value={item.modified} />
      </dd>
    </>
  )
}
