import { useEffect } from 'react'

interface Props {
  data?: { items: unknown[]; startIndex: number; totalCount?: number | null } // undefined after an error
  name: string // of the items, e.g. countries
  onChange: (startIndex: number, options?: { replace: boolean }) => void
  pageSize: number
  startIndex: number // of the requested page, data can still be the previous one
}

// shows which part of a list is visible, with buttons for the previous and next page; request the list with IncludeTotalCount
export function Pages({ data, name, onChange, pageSize, startIndex }: Props) {
  const totalCount = data?.totalCount ?? 0 // unknown after an error, which disables the next button
  // past the end, e.g. after the only item of the last page was deleted
  const isPastEnd = data !== undefined && data.items.length === 0 && startIndex > 0 && data.startIndex === startIndex
  useEffect(() => {
    if (isPastEnd) onChange(Math.max(0, Math.ceil(totalCount / pageSize) - 1) * pageSize, { replace: true })
  })

  return (
    <nav className="pages" aria-label={`Pages of ${name}`}>
      <button disabled={startIndex === 0} onClick={() => onChange(startIndex - pageSize)}>Previous</button>
      {/* screen readers read a status when it changes, e.g. after searching; an empty page that doesn't start at 0 is past the end and is replaced */}
      <span role="status">
        {data && (data.items.length > 0 ? `${data.startIndex + 1}-${data.startIndex + data.items.length} of ${totalCount}` : data.startIndex === 0 && `No ${name} found`)}
      </span>
      <button disabled={startIndex + pageSize >= totalCount} onClick={() => onChange(startIndex + pageSize)}>Next</button>
    </nav>
  )
}
