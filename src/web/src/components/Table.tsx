import type { ReactNode } from 'react'
import type { Order } from '../useListParameters'
import { SortableHeader } from './SortableHeader'

export interface Column<Item, Property extends string> {
  label: string
  property?: Property // what the api calls it when sorting; leave it out when the api can't sort by it
  value: (item: Item) => ReactNode
}

// a table whose headers sort when clicked
// cards: each row becomes a card when the list has little room (index.css); the first column is its title
// every element has its role explicitly: when the rows are shown as cards (CSS display), browsers can take the table roles away
export function Table<Item extends { id: string }, Property extends string>({
  caption,
  cards = false,
  columns,
  items,
  order,
  onSort,
}: {
  caption: string
  cards?: boolean
  columns: readonly Column<Item, Property>[]
  items: readonly Item[]
  order: readonly Order<Property>[]
  onSort: (property: Property) => void
}) {
  return (
    <table role="table" className={cards ? 'cards' : undefined}>
      <caption>{caption}</caption>
      <thead role="rowgroup">
        <tr role="row">
          {columns.map(({ label, property }) => {
            if (!property) return <th key={label} role="columnheader">{label}</th>
            const index = order.findIndex((x) => x.property === property)
            return (
              <SortableHeader
                key={label}
                ascending={order[index]?.ascending}
                label={label}
                onSort={() => onSort(property)}
                position={order.length > 1 ? index + 1 : undefined}
              />
            )
          })}
        </tr>
      </thead>
      <tbody role="rowgroup">
        {items.map((item) => (
          <tr key={item.id} role="row">
            {columns.map(({ label, value }) => (
              <td key={label} role="cell" data-label={label}>
                <span>{value(item)}</span>
              </td>
            ))}
          </tr>
        ))}
      </tbody>
    </table>
  )
}
