import type { Person } from '../../api'
import { DateTime } from '../dates/DateTime'
import type { Column } from './Table'

// the columns that lists share: a list puts them where it wants, and also has the filters of the same dates (createdFilters and modifiedFilters)
// using one doesn't compile when the api doesn't return the date or can't sort by it; the column "Deleted" is added by ListPage
export const createdColumn: Column<Pick<Person, 'created'>, 'CreatedOn'> = { label: 'Created', property: 'CreatedOn', value: ({ created }) => <DateTime value={created.on} /> }
export const modifiedColumn: Column<Pick<Person, 'modified'>, 'ModifiedOn'> = { label: 'Modified', property: 'ModifiedOn', value: ({ modified }) => <DateTime value={modified.on} /> }
