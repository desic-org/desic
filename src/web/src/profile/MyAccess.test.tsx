import { screen, within } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import { http, HttpResponse } from 'msw'
import { beforeEach, describe, expect, it } from 'vitest'
import App from '../app/App'
import { person, userWithPermission } from '../test/data'
import { renderPage } from '../test/renderPage'
import { server } from '../test/server'

const access = {
  directPermissions: ['countries.read'],
  permissions: ['countries.read', 'users.read'],
  roles: [
    { id: 'r1', name: 'Support', permissions: ['countries.read', 'users.read'] },
    { id: 'r2', name: 'Without permissions', permissions: [] },
  ],
  username: 'ada.lovelace',
}

function signedInAs(permissions: string[]) {
  server.use(http.get('/api/v1/me', () => HttpResponse.json({ ...userWithPermission, permissions })))
}

describe('MyAccess', () => {
  beforeEach(() => {
    server.use(http.get('/api/v1/me/access', () => HttpResponse.json(access)))
  })

  it.each([
    [[], false],
    [['roles.manage', 'users.manage-access', 'users.read', 'users.read-access'], false],
    [['roles.read', 'users.manage-access'], true],
  ])('shows the own roles and permissions without anything to change them, for a user with %j', async (permissions, canSeeRoles) => {
    signedInAs(permissions)

    renderPage(<App />, '/profile/access')

    const roles = await screen.findByRole('table', { name: 'Roles' })
    expect(screen.getByRole('heading', { name: 'Your access', level: 1 })).toBeInTheDocument()
    expect(within(roles).getAllByRole('row').map((x) => x.textContent)).toEqual(['Role', 'Support', 'Without permissions'])
    expect(within(roles).queryAllByRole('link').map((x) => x.getAttribute('href'))).toEqual(canSeeRoles ? ['/roles/r1', '/roles/r2'] : [])
    expect(within(screen.getByRole('table', { name: 'Permissions' })).getAllByRole('row').map((x) => x.textContent)).toEqual(['PermissionFrom', 'countries.read[Direct], Support', 'users.readSupport'])
    expect(within(screen.getByRole('main')).queryAllByRole('button')).toEqual([])
  })

  it('says that there are none', async () => {
    signedInAs([])
    server.use(http.get('/api/v1/me/access', () => HttpResponse.json({ directPermissions: [], permissions: [], roles: [], username: 'ada.lovelace' })))

    renderPage(<App />, '/profile/access')

    expect(await screen.findAllByText('None')).toHaveLength(2)
  })

  it('is opened from the profile, without any permission, and leads back to it', async () => {
    const user = userEvent.setup()
    signedInAs([])
    server.use(http.get('/api/v1/me/person', () => HttpResponse.json(person)))
    renderPage(<App />, '/profile')

    await user.click(await screen.findByRole('link', { name: 'Access' }))
    expect(await screen.findByRole('heading', { name: 'Your access', level: 1 })).toHaveFocus()
    expect(await screen.findByRole('table', { name: 'Permissions' })).toBeInTheDocument()

    await user.click(within(screen.getByRole('main')).getByRole('link', { name: 'Profile' }))
    expect(await screen.findByRole('heading', { name: 'Profile', level: 1 })).toBeInTheDocument()
  })

  it('shows the error of the api', async () => {
    signedInAs([])
    server.use(http.get('/api/v1/me/access', () => HttpResponse.json({ detail: 'Not today' }, { status: 500 })))

    renderPage(<App />, '/profile/access')

    expect(await screen.findByRole('alert')).toHaveTextContent('Not today')
  })
})
