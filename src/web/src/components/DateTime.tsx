import { use } from 'react'
import { DateFormats } from '../dateFormats'

// a moment, e.g. when something was created, in the time zone and format of the user; the tooltip also says the time zone
export function DateTime({ value }: { value: string }) {
  const { full, short } = use(DateFormats)
  const date = new Date(value)
  return <time dateTime={value} title={full.format(date)}>{short.format(date)}</time>
}
