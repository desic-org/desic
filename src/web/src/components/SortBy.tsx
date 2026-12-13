import { useId } from 'react'
import type { Order } from '../useListParameters'

// the stylesheet shows either this or the column headers of the table, depending on the space of the list
export function SortBy<Property extends string>({
  columns,
  order,
  onSort,
}: {
  columns: readonly { label: string; property: Property }[]
  order: Order<Property> // the first one
  onSort: (property: Property) => void
}) {
  const id = useId()
  const [direction, other] = order.ascending ? ['Ascending', 'descending'] : ['Descending', 'ascending']
  return (
    <div className="sort-by">
      <label htmlFor={id}>Sort by</label>
      <select id={id} value={order.property} onChange={(event) => onSort(event.target.value as Property)}>
        {columns.map(({ label, property }) => (
          <option key={property} value={property}>
            {label}
          </option>
        ))}
      </select>
      <button aria-label={`${direction}, change to ${other}`} onClick={() => onSort(order.property)}>
        {direction}
      </button>
    </div>
  )
}
