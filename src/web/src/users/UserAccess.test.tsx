import { screen, within } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import { http, HttpResponse } from 'msw'
import { describe, expect, it, vi } from 'vitest'
import App from '../app/App'
import { userWithPermission } from '../test/data'
import { renderPage } from '../test/renderPage'
import { server } from '../test/server'

const support = { id: 'r1', name: 'Support', permissions: ['people.read', 'users.read'] }
const editors = { id: 'r2', name: 'Editors', permissions: ['people.update'] }
const all = ['roles.read', 'users.manage-access', 'users.read', 'users.read-access']

interface Options {
  id?: string // of the user, as it is in the address
  left?: string[] // the own permissions after taking a role away from yourself
  own?: boolean // whether this is the signed-in user
  permissions?: string[]
  roles?: (typeof support)[]
}

// a small api with the access of one user
function start({ id = '1', left = [], own = false, permissions = all, roles = [support] }: Options = {}) {
  const requests: string[] = []
  let current = roles
  let mine = permissions
  const direct = new Set(['countries.read', 'people.read'])
  server.use(
    http.get('/api/v1/me', () => HttpResponse.json({ ...userWithPermission, id: own ? id.toLowerCase() : '9', permissions: mine })),
    http.get(`/api/v1/users/${id}/access`, () => {
      const permissions = [...new Set([...direct, ...current.flatMap((x) => x.permissions)])].sort()
      return HttpResponse.json({ directPermissions: [...direct], permissions, roles: current, username: 'ada.lovelace' })
    }),
    http.get('/api/v1/roles', ({ request }) => {
      const { search, searchParams } = new URL(request.url)
      requests.push(`roles${search}`)
      const items = [editors, support].filter((role) => role.name.toLowerCase().includes((searchParams.get('NameContains') ?? '').toLowerCase()))
      return HttpResponse.json({ items, startIndex: 0, totalCount: items.length })
    }),
    http.get('/api/v1/permissions', () => {
      requests.push('permissions')
      return HttpResponse.json({ items: ['countries.read', 'users.delete', 'users.read'].map((key) => ({ description: `About ${key}`, key })) })
    }),
    http.put(`/api/v1/users/${id}/roles/r2`, async ({ request }) => {
      requests.push(`put r2${await request.text()}`)
      current = [editors, ...current]
      return new HttpResponse(null, { status: 204 })
    }),
    http.put(`/api/v1/users/${id}/permissions/:permission`, ({ params }) => {
      if (params.permission === 'users.delete') return HttpResponse.json({ detail: 'Only users who have the same permissions can give them to others, missing: users.delete' }, { status: 403 })
      direct.add(String(params.permission))
      return new HttpResponse(null, { status: 204 })
    }),
    http.delete(`/api/v1/users/${id}/roles/:role`, ({ params }) => {
      requests.push(`delete ${String(params.role)}`)
      current = current.filter((x) => x.id !== params.role)
      if (own) mine = left
      return new HttpResponse(null, { status: 204 })
    }),
    http.delete(`/api/v1/users/${id}/permissions/:permission`, ({ params }) => {
      requests.push(`delete ${String(params.permission)}`)
      direct.delete(String(params.permission))
      return new HttpResponse(null, { status: 204 })
    }),
  )
  renderPage(<App />, `/users/${id}/access`)
  return requests
}

// the text of the cells of each row, without the one of the trash can
const rows = (table: string) => within(screen.getByRole('table', { name: table })).getAllByRole('row').slice(1).map((row) => within(row).getAllByRole('cell').slice(0, -1).map((cell) => cell.textContent))
const removeButtons = () => screen.queryAllByRole('button', { name: /^Remove (role|direct)/ }).map((x) => x.title)

describe('UserAccess', () => {
  it('shows the roles, and every permission with where it comes from; only roles and direct permissions can be removed', async () => {
    const requests = start({ roles: [editors, support] })

    expect(await screen.findByRole('heading', { name: 'Access of ada.lovelace', level: 1 })).toBeInTheDocument()
    expect(rows('Roles')).toEqual([['Editors'], ['Support']])
    expect(screen.getByRole('link', { name: 'Support' })).toHaveAttribute('href', '/roles/r1')
    expect(rows('Permissions')).toEqual([
      ['countries.read', '[Direct]'],
      ['people.read', '[Direct], Support'],
      ['people.update', 'Editors'],
      ['users.read', 'Support'],
    ])
    expect(removeButtons()).toEqual(['Remove role Editors', 'Remove role Support', 'Remove direct permission countries.read', 'Remove direct permission people.read'])
    const path = within(screen.getByRole('navigation', { name: 'Breadcrumb' }))
    expect(path.getByRole('link', { name: 'Users' })).toHaveAttribute('href', '/users')
    expect(path.getByRole('link', { name: 'ada.lovelace' })).toHaveAttribute('href', '/users/1')
    expect(requests).toEqual([]) // the lists to choose from are only needed when adding something
  })

  it('has no trash can for a permission of a role that is called [Direct]', async () => {
    start({ roles: [{ ...support, name: '[Direct]' }] })

    expect(await screen.findByRole('row', { name: 'users.read [Direct]' })).toBeInTheDocument()
    expect(removeButtons()).toEqual(['Remove role [Direct]', 'Remove direct permission countries.read', 'Remove direct permission people.read'])
  })

  it('says that a user has no roles and permissions', async () => {
    start({ roles: [] })
    server.use(http.get('/api/v1/users/1/access', () => HttpResponse.json({ directPermissions: [], permissions: [], roles: [], username: 'ada.lovelace' })))

    expect(await screen.findAllByText('None')).toHaveLength(2)
    expect(screen.queryByRole('table')).not.toBeInTheDocument()
  })

  it('only removes the direct permission, not the one of a role, and continues at the heading of the table', async () => {
    const user = userEvent.setup()
    const requests = start()

    await user.click(await screen.findByRole('button', { name: 'Remove direct permission people.read' }))
    expect(screen.getByText('Remove the direct permission people.read from ada.lovelace?')).toHaveFocus()
    await user.click(screen.getByRole('button', { name: 'Cancel' }))
    expect(screen.getByRole('button', { name: 'Remove direct permission people.read' })).toHaveFocus()
    expect(requests).toEqual([])
    await user.keyboard('{Enter}')
    await user.click(screen.getByRole('button', { name: 'Remove' }))

    await vi.waitFor(() => expect(rows('Permissions')).toEqual([['countries.read', '[Direct]'], ['people.read', 'Support'], ['users.read', 'Support']]))
    expect(requests).toEqual(['delete people.read'])
    expect(screen.getByRole('heading', { name: 'Permissions' })).toHaveFocus()
  })

  it('removes a role with its permissions, and continues at the heading of the table', async () => {
    const user = userEvent.setup()
    const requests = start()

    await user.click(await screen.findByRole('button', { name: 'Remove role Support' }))
    expect(screen.getByText('Remove the role Support from ada.lovelace?')).toHaveFocus()
    await user.click(screen.getByRole('button', { name: 'Remove' }))

    await vi.waitFor(() => expect(rows('Permissions')).toEqual([['countries.read', '[Direct]'], ['people.read', '[Direct]']]))
    expect(requests).toEqual(['delete r1'])
    expect(screen.getByText('None')).toBeInTheDocument()
    expect(screen.getByRole('heading', { name: 'Roles' })).toHaveFocus()
  })

  it('shows one question at a time, above the table that it is about', async () => {
    const user = userEvent.setup()
    start()

    await user.click(await screen.findByRole('button', { name: 'Remove role Support' }))
    const isAbove = (text: string, table: string) => Boolean(screen.getByText(text).compareDocumentPosition(screen.getByRole('table', { name: table })) & Node.DOCUMENT_POSITION_FOLLOWING)
    expect(isAbove('Remove the role Support from ada.lovelace?', 'Roles')).toBe(true)
    await user.click(screen.getByRole('button', { name: 'Remove direct permission people.read' }))

    expect(screen.queryByText('Remove the role Support from ada.lovelace?')).not.toBeInTheDocument()
    expect(isAbove('Remove the direct permission people.read from ada.lovelace?', 'Permissions')).toBe(true)
    expect(isAbove('Remove the direct permission people.read from ada.lovelace?', 'Roles')).toBe(false)
  })

  it('adds a role that the api finds while typing, and stays open to add another one', async () => {
    const user = userEvent.setup()
    const requests = start()

    const open = await screen.findByRole('button', { name: 'Add role' })
    expect(open).toHaveAttribute('aria-expanded', 'false')
    await user.click(open)
    expect(open).toHaveAttribute('aria-expanded', 'true')
    const field = screen.getByRole('combobox', { name: 'Role' })
    expect(field).toHaveFocus()
    expect(requests).toEqual([]) // nothing before the field is opened
    await user.click(field)
    await vi.waitFor(() => expect(screen.getAllByRole('option').map((x) => x.textContent)).toEqual(['Choose...', 'Editors', 'SupportAlready given']))
    await user.keyboard('ditor') // not the start of a word
    await vi.waitFor(() => expect(screen.getAllByRole('option').map((x) => x.textContent)).toEqual(['Editors']))
    await user.keyboard('{Enter}')
    await user.click(screen.getByRole('button', { name: 'Add' }))

    await vi.waitFor(() => expect(rows('Roles')).toEqual([['Editors'], ['Support']]))
    expect(screen.getByText('Editors added')).toBeInTheDocument()
    expect(requests).toEqual(['roles?Count=100&IncludeTotalCount=true&OrderBy=NameMatch&OrderBy=Name', 'roles?Count=100&IncludeTotalCount=true&OrderBy=NameMatch&OrderBy=Name&NameContains=ditor', 'put r2'])
    await user.click(screen.getByRole('button', { name: 'Close' }))
    expect(field).not.toBeInTheDocument()
    expect(open).toHaveFocus()
  })

  it('never adds a role that the user already has, nor another one instead of it', async () => {
    const user = userEvent.setup()
    const requests = start()

    await user.click(await screen.findByRole('button', { name: 'Add role' }))
    await user.keyboard('support')
    await vi.waitFor(() => expect(screen.getAllByRole('option').map((x) => x.textContent)).toEqual(['SupportAlready given']))
    await user.keyboard('{Enter}')
    await user.click(screen.getByRole('button', { name: 'Add' }))

    expect(screen.getByRole('combobox', { name: 'Role' })).toHaveAccessibleDescription('Choose a role')
    expect(requests.filter((x) => x.startsWith('put'))).toEqual([])
  })

  it('adds a permission directly, also one that the user has from a role, and shows why the api refuses one', async () => {
    const user = userEvent.setup()
    start()

    const open = await screen.findByRole('button', { name: 'Add permission' })
    await user.click(open)
    const field = screen.getByRole('combobox', { name: 'Permission' })
    await user.click(field)
    await screen.findByRole('option', { name: /^users.read/ })
    expect(screen.getAllByRole('option').map((x) => x.textContent)).toEqual(['Choose...', 'countries.readAbout countries.readAlready given', 'users.deleteAbout users.delete', 'users.readAbout users.read'])
    await user.click(screen.getByRole('option', { name: /^users.delete/ }))
    await user.click(screen.getByRole('button', { name: 'Add' }))
    expect(await screen.findByRole('alert')).toHaveTextContent('missing: users.delete')
    await user.click(field)
    await user.click(screen.getByRole('option', { name: /^users.read/ }))
    await user.click(screen.getByRole('button', { name: 'Add' }))

    await vi.waitFor(() => expect(rows('Permissions').at(-1)).toEqual(['users.read', '[Direct], Support']))
    expect(screen.queryByRole('alert')).not.toBeInTheDocument()
    await user.click(screen.getByRole('button', { name: 'Close' }))
    expect(open).toHaveFocus()
  })

  it('has one form at a time', async () => {
    const user = userEvent.setup()
    start()

    await user.click(await screen.findByRole('button', { name: 'Add role' }))
    await user.click(screen.getByRole('button', { name: 'Add permission' }))

    expect(screen.getByRole('combobox', { name: 'Permission' })).toHaveFocus()
    expect(screen.queryByRole('combobox', { name: 'Role' })).not.toBeInTheDocument()
  })

  it.each(['Add permission', 'Add role'])('keeps the form open until the api has answered, also after a click on "%s", otherwise nobody sees why it refuses', async (name) => {
    const user = userEvent.setup()
    let answer = () => {}
    const waiting = new Promise<void>((resolve) => (answer = resolve))
    start()
    server.use(
      http.put('/api/v1/users/1/permissions/users.delete', async () => {
        await waiting
        return HttpResponse.json({ detail: "You can't give this" }, { status: 403 })
      }),
    )

    await user.click(await screen.findByRole('button', { name: 'Add permission' }))
    await user.click(screen.getByRole('combobox', { name: 'Permission' }))
    await user.click(await screen.findByRole('option', { name: /^users.delete/ }))
    await user.click(screen.getByRole('button', { name: 'Add' }))
    await user.click(screen.getByRole('button', { name }))
    answer()

    expect(await screen.findByRole('alert')).toHaveTextContent("You can't give this")
    expect(screen.getByRole('combobox', { name: 'Permission' })).toHaveValue('users.delete')
  })

  it.each([
    [['users.read', 'users.read-access'], false],
    [['roles.read', 'users.read', 'users.read-access'], true],
  ])('only shows the access, without anything to change it, for a user with %j', async (permissions, canSeeRoles) => {
    start({ permissions })

    expect(await screen.findByRole('heading', { name: 'Access of ada.lovelace', level: 1 })).toBeInTheDocument()
    expect(screen.getAllByRole('columnheader').map((x) => x.textContent)).toEqual(['Role', 'Permission', 'From'])
    expect(within(screen.getByRole('table', { name: 'Permissions' })).getAllByRole('row').map((x) => x.textContent)).toEqual(['PermissionFrom', 'countries.read[Direct]', 'people.read[Direct], Support', 'users.readSupport'])
    expect(within(screen.getByRole('table', { name: 'Roles' })).queryAllByRole('link', { name: 'Support' })).toHaveLength(canSeeRoles ? 1 : 0)
    expect(within(screen.getByRole('main')).queryAllByRole('button')).toEqual([])
  })

  it('only has the trash cans without the permission to read roles', async () => {
    start({ permissions: ['users.manage-access', 'users.read', 'users.read-access'] })

    expect(await screen.findByRole('button', { name: 'Remove role Support' })).toBeInTheDocument()
    expect(removeButtons()).toHaveLength(3)
    expect(screen.queryByRole('button', { name: /^Add/ })).not.toBeInTheDocument()
    expect(screen.queryByRole('link', { name: 'Support' })).not.toBeInTheDocument()
  })

  // the api finds the user with capitals in the id too
  it.each(['1', 'A1'])('says that it is about your own access, and then shows that you may no longer see the page, with the id %s', async (id) => {
    const user = userEvent.setup()
    start({ id, left: ['users.read'], own: true })

    await user.click(await screen.findByRole('button', { name: 'Remove role Support' }))
    expect(screen.getByText('Remove the role Support from ada.lovelace? This is your own access.')).toHaveFocus()
    await user.click(screen.getByRole('button', { name: 'Remove' }))

    const heading = await screen.findByRole('heading', { name: 'No access' })
    await vi.waitFor(() => expect(heading).toHaveFocus())
    expect(within(screen.getByRole('navigation', { name: 'Main' })).getAllByRole('link').map((x) => x.textContent)).toEqual(['Users'])
  })

  it('closes the form to add something when you lose the permission to read roles', async () => {
    const user = userEvent.setup()
    start({ left: ['users.manage-access', 'users.read', 'users.read-access'], own: true })

    await user.click(await screen.findByRole('button', { name: 'Add permission' }))
    await user.click(screen.getByRole('button', { name: 'Remove role Support' }))
    await user.click(screen.getByRole('button', { name: 'Remove' }))

    await vi.waitFor(() => expect(screen.queryByRole('combobox')).not.toBeInTheDocument())
    expect(screen.getByRole('heading', { name: 'Roles' })).toHaveFocus()
    expect(removeButtons()).toEqual(['Remove direct permission countries.read', 'Remove direct permission people.read'])
  })

  it('shows the error of the api, e.g. for a deleted user', async () => {
    start()
    server.use(http.get('/api/v1/users/1/access', () => HttpResponse.json({ detail: "User with id '1' was not found" }, { status: 404 })))

    expect(await screen.findByRole('alert')).toHaveTextContent("User with id '1' was not found")
    expect(screen.getByRole('heading', { name: 'Access of User' })).toBeInTheDocument()
  })
})
