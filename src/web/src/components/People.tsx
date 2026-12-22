import type { PersonList, PersonOrderingProperty } from '../api'
import { createdFilters, modifiedFilters, type FilterOf } from '../filters'
import type { PageProps } from '../pages'
import { DateTime } from './DateTime'
import { ListLink } from './ListLink'
import { ListPage } from './ListPage'
import { personName } from './personName'
import type { Column } from './Table'

const columns: Column<PersonList['items'][number], PersonOrderingProperty>[] = [
  { label: 'Name', property: 'DisplayName', value: (person) => <ListLink to={`/people/${person.id}`}>{personName(person)}</ListLink> },
  { label: 'Given name', property: 'GivenName', value: (person) => person.givenName },
  { label: 'Family name', property: 'FamilyName', value: (person) => person.familyName },
  { label: 'Created', property: 'CreatedOn', value: (person) => <DateTime value={person.created.on} /> },
  { label: 'Modified', property: 'ModifiedOn', value: (person) => <DateTime value={person.modified.on} /> },
  { label: 'User', value: (person) => (person.userId ? 'Yes' : 'No') },
]

const filters: FilterOf<'/v1/people'>[] = [
  { kind: 'text', label: 'Name contains', property: 'NameContains' },
  { kind: 'yesNo', label: 'Has a user', property: 'HasUser' },
  ...createdFilters,
  ...modifiedFilters,
]

// a list that can be filtered, and sorted by one column; a person's name links to its page
export function People({ user }: PageProps) {
  return (
    <ListPage
      addPath={user.permissions.includes('people.create') ? '/people/new' : undefined}
      canReadDeleted={user.permissions.includes('people.read-deleted')}
      cards
      columns={columns}
      filters={filters}
      heading="People"
      name="people"
      path="/v1/people"
    />
  )
}
