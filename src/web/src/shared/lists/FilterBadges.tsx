import { use } from 'react'
import { DateFormats } from '../dates/dateFormats'
import { activeFilters, describe, type Filter, type FilterValues, type ItemFilter } from './filters'
import { focusFilterButton } from './focusFilterButton'
import { useItemName } from './useItemName'

// a badge per active filter, with a button that removes it, and one that removes them all
export function FilterBadges({ filters, onChange, values }: { filters: readonly Filter[]; onChange: (values: FilterValues) => void; values: FilterValues }) {
  const dateFormats = use(DateFormats)
  const active = activeFilters(filters, values)
  if (active.length === 0) return null

  return (
    <div className="badges">
      <ul aria-label="Active filters">
        {active.map((filter) => {
          const value = values[filter.property]!
          const remove = () => onChange({ ...values, [filter.property]: undefined })
          if (filter.kind === 'item') return <ItemBadge key={filter.property} filter={filter} id={String(value)} onRemove={remove} />
          return <Badge key={filter.property} text={describe(filter, value, dateFormats)} onRemove={remove} />
        })}
      </ul>
      {active.length > 1 && (
        <button ref={focusFilterButton} className="link" onClick={() => onChange({})}>
          Clear all
        </button>
      )}
    </div>
  )
}

function ItemBadge({ filter: { label, search }, id, onRemove }: { filter: ItemFilter; id: string; onRemove: () => void }) {
  return <Badge text={`${label}: ${useItemName(search, id)}`} onRemove={onRemove} />
}

function Badge({ onRemove, text }: { onRemove: () => void; text: string }) {
  return (
    <li ref={focusFilterButton} className="badge">
      <span>{text}</span>
      <button aria-label={`Remove filter ${text}`} title={`Remove filter ${text}`} onClick={onRemove}>
        <svg viewBox="0 0 12 12" aria-hidden="true"><path d="M2 2l8 8M10 2l-8 8" /></svg>
      </button>
    </li>
  )
}
