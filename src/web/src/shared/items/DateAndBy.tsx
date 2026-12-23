import type { Person } from '../../api'
import { DateTime } from '../dates/DateTime'
import { ItemLink } from './ItemLink'

// when something was created, modified or deleted, and by whom, e.g. "Dec 9, 2026, 2:58 PM by alice", with a link to who did it when there is a page for it that the user may see
// the name is the one at that moment, so the page of someone who was renamed since shows another one; everything that changes data has a name now, without one it is the type
export function DateAndBy({ value: { by, on } }: { value: Person['created'] }) {
  const label = by.name ? `${by.type.name} ${by.name}` : undefined // e.g. User alice
  return (
    <>
      <DateTime value={on} /> by <ItemLink type={by.type.key} id={by.id} label={label}>{by.name || by.type.name}</ItemLink>
    </>
  )
}
