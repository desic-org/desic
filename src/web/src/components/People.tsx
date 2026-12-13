import { getUrl, type PersonList, type PersonOrderingProperty } from '../api'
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
  { label: 'Created', property: 'CreatedOn', value: (person) => <DateTime value={person.createdOn} /> },
  { label: 'User', value: (person) => (person.userId ? 'Yes' : 'No') },
]

// a list that can be searched, and sorted by one column; a person's name links to its page
export function People({ user }: PageProps) {
  return (
    <ListPage
      addPath={user.permissions.includes('people.create') ? '/people/new' : undefined}
      cards
      columns={columns}
      getUrl={(query, search) => getUrl('/v1/people', { query: { ...query, NameContains: search } })}
      heading="People"
      name="people"
      searchLabel="Search people"
    />
  )
}
