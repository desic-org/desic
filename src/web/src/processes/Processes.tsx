import type { ProcessList, ProcessOrderingProperty, ProcessStatus } from '../api'
import { DateTime } from '../shared/dates/DateTime'
import { Duration } from '../shared/dates/Duration'
import { createdByColumn, createdColumn, idColumn, modifiedByColumn, modifiedColumn } from '../shared/lists/dateColumns'
import type { FilterOf } from '../shared/lists/filters'
import { ListLink } from '../shared/lists/ListLink'
import { ListPage } from '../shared/lists/ListPage'
import type { Column } from '../shared/lists/Table'
import { processStatuses } from './processStatuses'

const columns: Column<ProcessList['items'][number], ProcessOrderingProperty>[] = [
  { label: 'Name', property: 'Name', value: (process) => <ListLink to={`/processes/${process.id}`}>{process.name}</ListLink> },
  { label: 'Status', value: (process) => processStatuses[process.status] },
  { label: 'Started', property: 'StartedOn', value: (process) => process.startedOn && <DateTime value={process.startedOn} /> },
  { label: 'Ended', property: 'EndedOn', value: (process) => process.endedOn && <DateTime value={process.endedOn} /> },
  { label: 'Duration', value: (process) => <Duration from={process.startedOn} to={process.endedOn} /> },
  { isExtra: true, label: 'Message', value: (process) => process.message },
  { ...createdColumn, isExtra: true }, // nearly the same as when it started
  createdByColumn,
  { ...modifiedColumn, isExtra: true },
  modifiedByColumn,
  idColumn,
]

const filters: FilterOf<'/v1/processes'>[] = [
  { kind: 'text', label: 'Name contains', property: 'NameContains' },
  { kind: 'choice', label: 'Status', property: 'Status', offText: 'Any', choices: Object.entries(processStatuses) as [ProcessStatus, string][] },
  { kind: 'dateTime', label: 'Started from', property: 'StartedOnMin' },
  { kind: 'dateTime', label: 'Started until', property: 'StartedOnMax' },
]

// a list that is only to look at, with the newest process first; the name of a process links to its page
export function Processes() {
  return <ListPage cards columns={columns} defaultOrder={{ ascending: false, property: 'StartedOn' }} filters={filters} heading="Processes" name="processes" path="/v1/processes" />
}
