import type { Person } from '../../api'
import { DateTime } from '../dates/DateTime'
import { Actor } from './Actor'

// when something was created, modified or deleted, and by whom, e.g. "12/09/2026, 02:58 PM by alice"
export function DateAndBy({ value: { by, on } }: { value: Person['created'] }) {
  return (
    <>
      <DateTime value={on} /> by <Actor value={by} />
    </>
  )
}
