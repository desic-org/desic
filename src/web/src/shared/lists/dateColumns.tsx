import type { Person } from '../../api'
import { DateTime } from '../dates/DateTime'
import { Actor } from '../items/Actor'
import type { Column } from './Table'

// the columns that lists share: a list puts them where it wants, and also has the filters of the same dates (createdFilters and modifiedFilters)
// using one doesn't compile when the api doesn't return the date or can't sort by it; the column "Deleted" is added by ListPage
export const createdColumn: Column<Pick<Person, 'created'>, 'CreatedOn'> = { label: 'Created', property: 'CreatedOn', value: ({ created }) => <DateTime value={created.on} /> }
export const modifiedColumn: Column<Pick<Person, 'modified'>, 'ModifiedOn'> = { label: 'Modified', property: 'ModifiedOn', value: ({ modified }) => <DateTime value={modified.on} /> }

// by whom, and the id: every list has them, but only shows them when the user chose them; the api can't sort by who did it
export const createdByColumn: Column<Pick<Person, 'created'>> = { isExtra: true, label: 'Created by', value: ({ created }) => <Actor value={created.by} /> }
export const modifiedByColumn: Column<Pick<Person, 'modified'>> = { isExtra: true, label: 'Modified by', value: ({ modified }) => <Actor value={modified.by} /> }
export const idColumn: Column<Pick<Person, 'id'>, 'Id'> = { isExtra: true, label: 'Id', property: 'Id', value: ({ id }) => <span className="id">{id}</span> }
