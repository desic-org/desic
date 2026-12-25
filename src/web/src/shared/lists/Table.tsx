import type { ReactNode } from 'react'
import { SortableHeader } from './SortableHeader'
import type { Order } from './useListParameters'

export interface Column<Item, Property extends string = never> {
  isAction?: boolean // has a button instead of a value: a card shows it without the label, and nothing for an item without a button; can't be hidden
  isExtra?: boolean // in a list: only shown when the user chose it
  label: string // differs from the others: in a list, what the user chose is saved by it (50 characters at most)
  property?: Property // what the api calls it when sorting; leave it out when the api can't sort by it
  value: (item: Item) => ReactNode
}

// a table, named by its caption or by the heading above it (labelledBy); with onSort, the headers of columns with a property sort when clicked
// cards: each row becomes a card when there is little room (index.css); the first column is its title
// every element has its role explicitly: when the rows are shown as cards (CSS display), browsers can take the table roles away
export function Table<Item extends { id: string }, Property extends string = never>({
  caption,
  cards = false,
  columns,
  items,
  labelledBy,
  order = [],
  onSort,
}: {
  caption?: string
  cards?: boolean
  columns: readonly Column<Item, Property>[]
  items: readonly Item[]
  labelledBy?: string // the id of the heading
  order?: readonly Order<Property>[]
  onSort?: (property: Property) => void
}) {
  return (
    <table role="table" className={cards ? 'cards' : undefined} aria-labelledby={labelledBy}>
      {caption && <caption>{caption}</caption>}
      <thead role="rowgroup">
        <tr role="row">
          {columns.map(({ label, property }) => {
            if (!property || !onSort) return <th key={label} role="columnheader">{label}</th>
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
            {columns.map(({ isAction, label, value }) => (
              <td key={label} role="cell" className={isAction ? 'action' : undefined} data-label={label}>
                <span>{value(item)}</span>
              </td>
            ))}
          </tr>
        ))}
      </tbody>
    </table>
  )
}
