import { use } from 'react'
import { DateFormats } from './dateFormats'

// how long something took, in the language of the user; nothing when a date is missing, or when the end is before the start
export function Duration({ from, to }: { from?: string | null; to?: string | null }) {
  const { formatDuration } = use(DateFormats)
  const milliseconds = from && to ? Date.parse(to) - Date.parse(from) : -1
  return milliseconds >= 0 ? <span>{formatDuration(milliseconds)}</span> : null
}
