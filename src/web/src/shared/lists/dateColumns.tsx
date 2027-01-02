import type { Person } from '../../api'
import { DateTime } from '../dates/DateTime'
import { Actor } from '../items/Actor'
import type { Column } from './Table'

// the columns that lists share: a list puts them where it wants, and also has the filters of the dates that it shows by default (createdFilters and modifiedFilters)
// using one doesn't compile when the api doesn't return the date or can't sort by it; the column "Deleted" is added by ListPage
export const createdColumn: Column<Pick<Person, 'created'>, 'CreatedOn'> = { label: 'Created', property: 'CreatedOn', value: ({ created }) => <DateTime value={created.on} /> }
export const modifiedColumn: Column<Pick<Person, 'modified'>, 'ModifiedOn'> = { label: 'Modified', property: 'ModifiedOn', value: ({ modified }) => <DateTime value={modified.on} /> }

// by whom, and the id, which are only shown when the user chose them: every list has the id, and the other two when the api returns who did it; the api can't sort by who did it
export const createdByColumn: Column<Pick<Person, 'created'>> = { isExtra: true, label: 'Created by', value: ({ created }) => <Actor value={created.by} /> }
export const modifiedByColumn: Column<Pick<Person, 'modified'>> = { isExtra: true, label: 'Modified by', value: ({ modified }) => <Actor value={modified.by} /> }
// an id can break after each hyphen, which Firefox only does with a <wbr>; otherwise a list with it is too wide for a phone
export const idColumn: Column<Pick<Person, 'id'>, 'Id'> = {
  isExtra: true,
  label: 'Id',
  property: 'Id',
  value: ({ id }) => <span className="id">{id.split('-').flatMap((part, i) => (i === 0 ? [part] : ['-', <wbr key={i} />, part]))}</span>,
}
