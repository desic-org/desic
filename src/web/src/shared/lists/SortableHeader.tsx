import { focusFilterButton } from './focusFilterButton'

interface Props {
  ascending?: boolean // undefined: not sorted by this column
  label: string
  onSort: () => void
  position?: number // only when sorted by several columns: 1 for the column that is sorted first
}

// the header of a table column that can be sorted by clicking it
export function SortableHeader({ ascending, label, onSort, position }: Props) {
  // only for one column at a time; when there are several, describe the complete order in the caption of the table
  const ariaSort = ascending === undefined || (position ?? 1) > 1 ? undefined : ascending ? 'ascending' : 'descending'
  return (
    <th ref={focusFilterButton} role="columnheader" aria-sort={ariaSort}>
      <button className="sort" onClick={onSort}>
        {label}
        <span aria-hidden="true">{ascending !== undefined && `${ascending ? '▲' : '▼'}${position ?? ''}`}</span>
      </button>
    </th>
  )
}
