import { useEffect } from 'react'
import { focusFilterButton } from './focusFilterButton'
import { pageSizes } from './useListParameters'

interface Props {
  data?: { items: unknown[]; startIndex: number; totalCount?: number | null } // undefined after an error
  emptyText?: string // why the list is empty; undefined while that isn't known
  isEmpty: boolean // the whole list, not only a page past the end
  name: string // of the items, e.g. countries
  onChange: (startIndex: number, options?: { replace: boolean }) => void
  onPageSizeChange: (pageSize: number) => void
  pageSize: number
  startIndex: number // of the requested page, data can still be the previous one
}

// shows which part of a list is visible, with buttons for the previous and next page and how many items a page has, or why the list is empty; request the list with IncludeTotalCount
export function Pages({ data, emptyText, isEmpty, name, onChange, onPageSizeChange, pageSize, startIndex }: Props) {
  const totalCount = data?.totalCount ?? 0 // unknown after an error, which disables the next button
  // past the end, e.g. after the only item of the last page was deleted
  const isPastEnd = data !== undefined && data.items.length === 0 && startIndex > 0 && data.startIndex === startIndex
  useEffect(() => {
    if (isPastEnd) onChange(Math.max(0, Math.ceil(totalCount / pageSize) - 1) * pageSize, { replace: true })
  })

  return (
    <nav className="pages" aria-label={`Pages of ${name}`}>
      {!isEmpty && <button ref={focusFilterButton} disabled={startIndex === 0} onClick={() => onChange(startIndex - pageSize)}>Previous</button>}
      {/* screen readers read a status when it changes, e.g. after filtering; a page past the end has no text, since it is replaced */}
      <span role="status">
        {isEmpty ? emptyText : data && data.items.length > 0 && `${data.startIndex + 1}-${data.startIndex + data.items.length} of ${totalCount}`}
      </span>
      {!isEmpty && (
        <>
          <button ref={focusFilterButton} disabled={startIndex + pageSize >= totalCount} onClick={() => onChange(startIndex + pageSize)}>Next</button>
          <label className="page-size">
            Per page
            <select ref={focusFilterButton} value={pageSize} onChange={(event) => onPageSizeChange(Number(event.target.value))}>
              {pageSizes.map((x) => <option key={x}>{x}</option>)}
            </select>
          </label>
        </>
      )}
    </nav>
  )
}
