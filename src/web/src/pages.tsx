import type { ComponentType } from 'react'
import type { CurrentUser, Person } from './api'
import { AddPerson } from './components/AddPerson'
import { Countries } from './components/Countries'
import { EditMyContactDetails, EditMyDetails } from './components/EditMyDetails'
import { EditPerson, EditPersonContactDetails } from './components/EditPerson'
import { Home } from './components/Home'
import { People } from './components/People'
import { PersonDetails } from './components/PersonDetails'
import { Profile } from './components/Profile'
import { UserDetails } from './components/UserDetails'
import { Users } from './components/Users'

export interface PageProps {
  user: CurrentUser
  hasMenu: boolean // false when the user's permissions allow none of the pages in the menu
  onPersonSaved: (person: Person) => void // gets the user's own person after each change, since the greeting shows its name, and dates use its locale and time zone
}

interface Page {
  path: string
  Component: ComponentType<PageProps>
  entityType?: string // only for the page of an item (/:id): the key of its entity type in the api (SystemEntityTypes.cs), so that others can link to it with ItemLink
  menuLabel?: string // only pages with one are in the menu
  permissions?: string[] // all of them are needed to see the page and its menu item; only decides what to show, the api checks them itself
}

// every page, in the order of the menu; to add one, add it here
export const pages: Page[] = [
  { path: '/', Component: Home },
  { path: '/profile', Component: Profile },
  { path: '/profile/edit', Component: EditMyDetails },
  { path: '/profile/contact-details/edit', Component: EditMyContactDetails },
  { path: '/countries', Component: Countries, menuLabel: 'Countries', permissions: ['countries.read'] },
  { path: '/people', Component: People, menuLabel: 'People', permissions: ['people.read'] },
  { path: '/people/new', Component: AddPerson, permissions: ['people.read', 'people.create'] },
  { path: '/people/:id', Component: PersonDetails, entityType: 'pers', permissions: ['people.read'] },
  { path: '/people/:id/edit', Component: EditPerson, permissions: ['people.read', 'people.update'] },
  { path: '/people/:id/contact-details/edit', Component: EditPersonContactDetails, permissions: ['people.read', 'people.update', 'people.read-contact-details'] },
  { path: '/users', Component: Users, menuLabel: 'Users', permissions: ['users.read'] },
  { path: '/users/:id', Component: UserDetails, entityType: 'user', permissions: ['users.read'] },
]
