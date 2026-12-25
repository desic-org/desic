import type { Person } from '../../api'
import { ItemLink } from './ItemLink'

// by whom something was created, modified or deleted, with a link to who did it when there is a page for it that the user may see
// the name is the one at that moment, so the page of someone who was renamed since shows another one; everything that changes data has a name now, without one it is the type
export function Actor({ value: { id, name, type } }: { value: Person['created']['by'] }) {
  const label = name ? `${type.name} ${name}` : undefined // e.g. User alice
  return <ItemLink type={type.key} id={id} label={label}>{name || type.name}</ItemLink>
}
