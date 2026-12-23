import { use } from 'react'
import { DateFormats } from '../dates/dateFormats'
import { activeFilters, describe, type Filter, type FilterValues } from './filters'
import { focusFilterButton } from './focusFilterButton'

// a badge per active filter, with a button that removes it, and one that removes them all
export function FilterBadges({ filters, onChange, values }: { filters: readonly Filter[]; onChange: (values: FilterValues) => void; values: FilterValues }) {
  const dateFormats = use(DateFormats)
  const active = activeFilters(filters, values)
  if (active.length === 0) return null

  return (
    <div className="badges">
      <ul aria-label="Active filters">
        {active.map((filter) => {
          const text = describe(filter, values[filter.property]!, dateFormats)
          return (
            <li key={filter.property} ref={focusFilterButton} className="badge">
              <span>{text}</span>
              <button aria-label={`Remove filter ${text}`} title={`Remove filter ${text}`} onClick={() => onChange({ ...values, [filter.property]: undefined })}>
                <svg viewBox="0 0 12 12" aria-hidden="true"><path d="M2 2l8 8M10 2l-8 8" /></svg>
              </button>
            </li>
          )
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
