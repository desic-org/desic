import type { ComponentType } from 'react'
import type { CurrentUser, Person } from '../api'
import { Countries } from '../countries/Countries'
import { EntityTypeDetails } from '../entity-types/EntityTypeDetails'
import { EntityTypes } from '../entity-types/EntityTypes'
import { LabelDetails } from '../labels/LabelDetails'
import { Labels } from '../labels/Labels'
import { AddPerson } from '../people/AddPerson'
import { EditPerson, EditPersonContactDetails } from '../people/EditPerson'
import { People } from '../people/People'
import { PersonDetails } from '../people/PersonDetails'
import { EditMyContactDetails, EditMyDetails } from '../profile/EditMyDetails'
import { MyAccess } from '../profile/MyAccess'
import { MyPreferences } from '../profile/MyPreferences'
import { Profile } from '../profile/Profile'
import { AddRole } from '../roles/AddRole'
import { EditRole } from '../roles/EditRole'
import { ProcessDetails } from '../processes/ProcessDetails'
import { Processes } from '../processes/Processes'
import { RoleDetails } from '../roles/RoleDetails'
import { Roles } from '../roles/Roles'
import { System } from '../system/System'
import { EditUser } from '../users/EditUser'
import { UserAccess } from '../users/UserAccess'
import { UserDetails } from '../users/UserDetails'
import { Users } from '../users/Users'
import { Home } from './Home'

export interface PageProps {
  user: CurrentUser // while the system is read-only without the permissions to change something
  hasMenu: boolean // false when the user's permissions allow none of the pages in the menu
  onOwnAccessChanged: () => void // loads the user with their permissions again; call it after every change that can be about the user's own access
  onPersonSaved: (person: Person) => void // gets the user's own person after each change, since the greeting shows its name, and dates use its locale and time zone
}

interface Page {
  path: string
  Component: ComponentType<PageProps>
  entityType?: string // only for the page of an item (/:id): the key of its entity type in the api (SystemEntityTypes.cs), so that others can link to it with ItemLink
  menuLabel?: string // only pages with one are in the menu
  permissions?: string[] // all of them are needed to see the page and its menu item; only decides what to show, the api checks them itself
}

// every page, in the order of the menu, which is alphabetical; to add one, add it here
// an address without a parameter has to be before the one that also fits it, as /people/new and /people/:id: Layout takes the first one for the permissions
export const pages: Page[] = [
  { path: '/', Component: Home },
  { path: '/profile', Component: Profile },
  { path: '/profile/access', Component: MyAccess },
  { path: '/profile/edit', Component: EditMyDetails },
  { path: '/profile/contact-details/edit', Component: EditMyContactDetails },
  { path: '/profile/preferences', Component: MyPreferences },
  { path: '/countries', Component: Countries, menuLabel: 'Countries', permissions: ['countries.read'] },
  { path: '/entity-types', Component: EntityTypes, menuLabel: 'Entity types', permissions: ['entity-types.read'] },
  { path: '/entity-types/:id', Component: EntityTypeDetails, entityType: 'enty', permissions: ['entity-types.read'] },
  { path: '/labels', Component: Labels, menuLabel: 'Labels', permissions: ['labels.read'] },
  { path: '/labels/:id', Component: LabelDetails, entityType: 'labl', permissions: ['labels.read'] },
  { path: '/people', Component: People, menuLabel: 'People', permissions: ['people.read'] },
  { path: '/people/new', Component: AddPerson, permissions: ['people.read', 'people.create'] },
  { path: '/people/:id', Component: PersonDetails, entityType: 'pers', permissions: ['people.read'] },
  { path: '/people/:id/edit', Component: EditPerson, permissions: ['people.read', 'people.update'] },
  { path: '/people/:id/contact-details/edit', Component: EditPersonContactDetails, permissions: ['people.read', 'people.update', 'people.read-contact-details'] },
  { path: '/processes', Component: Processes, menuLabel: 'Processes', permissions: ['processes.read'] },
  { path: '/processes/:id', Component: ProcessDetails, entityType: 'proc', permissions: ['processes.read'] },
  { path: '/roles', Component: Roles, menuLabel: 'Roles', permissions: ['roles.read'] },
  { path: '/roles/new', Component: AddRole, permissions: ['roles.read', 'roles.manage'] },
  { path: '/roles/:id', Component: RoleDetails, entityType: 'role', permissions: ['roles.read'] },
  { path: '/roles/:id/edit', Component: EditRole, permissions: ['roles.read', 'roles.manage'] },
  { path: '/system', Component: System, menuLabel: 'System', permissions: ['system.manage-mode'] },
  { path: '/users', Component: Users, menuLabel: 'Users', permissions: ['users.read'] },
  { path: '/users/:id', Component: UserDetails, entityType: 'user', permissions: ['users.read'] },
  { path: '/users/:id/edit', Component: EditUser, permissions: ['users.read', 'users.update'] },
  { path: '/users/:id/access', Component: UserAccess, permissions: ['users.read', 'users.read-access'] },
]
