import { screen, within } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import { http, HttpResponse } from 'msw'
import { Route, Routes } from 'react-router'
import { describe, expect, it, vi } from 'vitest'
import App from '../app/App'
import { createdAndModified, deleted, pageProps, userWithPermission } from '../test/data'
import { renderPage } from '../test/renderPage'
import { server } from '../test/server'
import { RoleDetails } from './RoleDetails'

const role = { ...createdAndModified('2026-01-01T10:00:00Z'), id: 'r1', isSystem: false, name: 'Support', permissions: ['people.read', 'users.read'] }

function load(values: object = {}) {
  server.use(http.get('/api/v1/roles/r1', () => HttpResponse.json({ ...role, ...values }, { headers: { ETag: '"1"' } })))
}

function renderDetails(permissions = ['roles.manage', 'roles.read-deleted'], onOwnAccessChanged = () => {}) {
  renderPage(
    <Routes>
      <Route path="/roles/:id" element={<RoleDetails {...pageProps(permissions)} onOwnAccessChanged={onOwnAccessChanged} />} />
    </Routes>,
    '/roles/r1',
  )
}

// everything that changes the role; "Copy id" doesn't
const changeButtons = () => [...screen.queryAllByRole('link', { name: 'Edit' }), ...screen.queryAllByRole('button')].map((x) => x.textContent || x.title).filter((x) => x !== 'Copy id')

describe('RoleDetails', () => {
  it('shows the values and the permissions of a role', async () => {
    load()

    renderDetails()

    expect(await screen.findByRole('heading', { name: 'Support', level: 1 })).toBeInTheDocument()
    expect(screen.getAllByRole('term').map((x) => x.textContent)).toEqual(['Name', 'Created', 'Modified', 'Id'])
    expect(within(screen.getByRole('table', { name: 'Permissions' })).getAllByRole('row').map((x) => x.textContent)).toEqual(['PermissionRemove', 'people.read', 'users.read'])
    expect(within(screen.getByRole('navigation', { name: 'Breadcrumb' })).getByRole('link', { name: 'Roles' })).toHaveAttribute('href', '/roles')
    expect(screen.getByRole('link', { name: 'Edit' })).toHaveAttribute('href', '/roles/r1/edit')
    expect(changeButtons()).toEqual(['Edit', 'Delete role', 'Add permission', 'Remove permission people.read', 'Remove permission users.read'])
    expect(screen.queryByText(/every permission/)).not.toBeInTheDocument()
  })

  it('has no link to change the name without an ETag, which saving needs', async () => {
    server.use(http.get('/api/v1/roles/r1', () => HttpResponse.json(role)))

    renderDetails()

    expect(await screen.findByRole('button', { name: 'Delete role' })).toBeInTheDocument()
    expect(screen.queryByRole('link', { name: 'Edit' })).not.toBeInTheDocument()
  })

  it.each([
    [{}, ['users.read-access', 'users.read'], '/users?role=R%26D+team'],
    [{ isSystem: true }, ['users.read-access', 'users.read'], '/users?role=R%26D+team'],
    [{}, ['users.read-access'], undefined],
    [{}, ['users.read', 'users.manage-access', 'roles.manage'], undefined],
    [{ deleted }, ['users.read-access', 'users.read'], undefined], // another role can have the name now
  ])('links a role with %j to the users who have it, for a user with %j: %s', async (values, permissions, address) => {
    load({ name: 'R&D team', ...values })

    renderDetails(permissions)

    expect(await screen.findByRole('button', { name: 'Copy id' })).toBeInTheDocument()
    expect(screen.queryByRole('link', { name: 'Users with this role' })?.getAttribute('href')).toBe(address)
  })

  it('says that a role has no permissions', async () => {
    load({ permissions: [] })

    renderDetails()

    expect(await screen.findByText('None')).toBeInTheDocument()
    expect(screen.queryByRole('table')).not.toBeInTheDocument()
  })

  it('shows why a role that someone has can not be deleted, and lets the user try again', async () => {
    const user = userEvent.setup()
    load()
    server.use(
      http.delete('/api/v1/roles/r1', () => {
        ;(document.activeElement as HTMLElement).blur() // as a browser does when a button that has the focus is disabled, but jsdom doesn't
        return HttpResponse.json({ detail: "The role 'Support' can't be deleted because there are users who have it" }, { status: 409 })
      }),
    )
    renderDetails()

    await user.click(await screen.findByRole('button', { name: 'Delete role' }))
    expect(screen.getByText('Delete the role Support?')).toHaveFocus()
    expect(changeButtons().slice(0, 3)).toEqual(['Edit', 'Delete', 'Cancel'])
    await user.click(screen.getByRole('button', { name: 'Delete' }))

    expect(await screen.findByRole('alert')).toHaveTextContent("The role 'Support' can't be deleted because there are users who have it")
    await vi.waitFor(() => expect(screen.getByRole('button', { name: 'Delete' })).toHaveFocus())
    await user.click(screen.getByRole('button', { name: 'Cancel' }))
    expect(screen.getByRole('button', { name: 'Delete role' })).toHaveFocus()
    expect(window.location.pathname).toBe('/roles/r1')
  })

  it('goes to the list after deleting the role', async () => {
    const user = userEvent.setup()
    load()
    server.use(http.delete('/api/v1/roles/r1', () => new HttpResponse(null, { status: 204 })))
    renderDetails()

    await user.click(await screen.findByRole('button', { name: 'Delete role' }))
    await user.click(screen.getByRole('button', { name: 'Delete' }))

    await vi.waitFor(() => expect(window.location.pathname).toBe('/roles'))
  })

  it('says that a system role can not be changed, and has no button for it', async () => {
    load({ isSystem: true })

    renderDetails()

    expect(await screen.findByText("This role has every permission, and can't be changed or deleted.")).toBeInTheDocument()
    expect(within(screen.getByRole('table', { name: 'Permissions' })).getByRole('columnheader')).toHaveTextContent('Permission') // no other column
    expect(changeButtons()).toEqual([])
  })

  it('shows a deleted role with the permissions that it had, without a button to change it', async () => {
    server.use(http.get('/api/v1/roles/r1', ({ request }) => (new URL(request.url).searchParams.get('Deleted') === 'Only' ? HttpResponse.json({ ...role, deleted }, { headers: { ETag: '"1"' } }) : HttpResponse.json({}, { status: 404 }))))

    renderDetails()

    expect(await screen.findByText(/^Deleted on/)).toBeInTheDocument()
    expect(screen.getByRole('row', { name: 'people.read' })).toBeInTheDocument()
    expect(changeButtons()).toEqual([])
  })

  it('does not ask for a deleted role with only the permission for other deleted items', async () => {
    const asked: string[] = []
    server.use(http.get('/api/v1/roles/r1', ({ request }) => { asked.push(new URL(request.url).search); return HttpResponse.json({ detail: 'Not found' }, { status: 404 }) }))

    renderDetails(['users.read-deleted', 'people.read-deleted'])

    expect(await screen.findByRole('alert')).toHaveTextContent('Not found')
    expect(asked).toEqual([''])
  })

  // a role whose permissions the test can change, as the api does
  function loadChangingRole() {
    const permissions = new Set(role.permissions)
    const requests: string[] = []
    server.use(
      http.get('/api/v1/roles/r1', () => HttpResponse.json({ ...role, permissions: [...permissions] })),
      http.get('/api/v1/permissions', () => {
        requests.push('list')
        return HttpResponse.json({ items: [{ description: 'See people', key: 'people.read' }, { description: 'See users', key: 'users.read' }, { description: 'Change users', key: 'users.update' }, { description: 'Delete users', key: 'users.delete' }] })
      }),
      http.put('/api/v1/roles/r1/permissions/:permission', async ({ params, request }) => {
        requests.push(`put ${String(params.permission)}${await request.text()}`)
        if (params.permission === 'users.delete') return HttpResponse.json({ detail: "You can't give the permission users.delete" }, { status: 403 })
        permissions.add(String(params.permission))
        return new HttpResponse(null, { status: 204 })
      }),
      http.delete('/api/v1/roles/r1/permissions/:permission', ({ params }) => {
        requests.push(`delete ${String(params.permission)}`)
        permissions.delete(String(params.permission))
        return new HttpResponse(null, { status: 204 })
      }),
    )
    return requests
  }

  it('adds permissions that the role does not have, one after the other', async () => {
    const user = userEvent.setup()
    const onOwnAccessChanged = vi.fn()
    const requests = loadChangingRole()
    renderDetails(['roles.manage'], onOwnAccessChanged)

    const open = await screen.findByRole('button', { name: 'Add permission' })
    expect(open).toHaveAttribute('aria-expanded', 'false')
    expect(requests).toEqual([]) // the permissions to choose from are only needed now
    await user.click(open)
    const field = screen.getByRole('combobox', { name: 'Permission' })
    expect(field).toHaveFocus()
    await user.click(field)
    await screen.findByRole('option', { name: /^users.update/ })
    expect(screen.getAllByRole('option').map((x) => x.textContent)).toEqual(['Choose...', 'people.readSee peopleAlready given', 'users.readSee usersAlready given', 'users.updateChange users', 'users.deleteDelete users'])
    await user.click(screen.getByRole('option', { name: /^users.update/ }))
    await user.click(screen.getByRole('button', { name: 'Add' }))

    expect(await screen.findByRole('button', { name: 'Remove permission users.update' })).toBeInTheDocument()
    expect(requests).toEqual(['list', 'put users.update'])
    expect(onOwnAccessChanged).toHaveBeenCalledOnce() // the user can have this role
    await user.click(field)
    expect(screen.getAllByRole('option').map((x) => x.textContent)).toEqual(['Choose...', 'people.readSee peopleAlready given', 'users.readSee usersAlready given', 'users.updateChange usersAlready given', 'users.deleteDelete users'])

    await user.keyboard('{Escape}')
    await user.click(screen.getByRole('button', { name: 'Close' }))
    expect(field).not.toBeInTheDocument()
    expect(open).toHaveFocus()
  })

  it('shows the message of the api for a permission that the user does not have', async () => {
    const user = userEvent.setup()
    const onOwnAccessChanged = vi.fn()
    loadChangingRole()
    renderDetails(['roles.manage'], onOwnAccessChanged)

    await user.click(await screen.findByRole('button', { name: 'Add permission' }))
    await user.click(screen.getByRole('combobox', { name: 'Permission' }))
    await user.click(await screen.findByRole('option', { name: /^users.delete/ }))
    await user.click(screen.getByRole('button', { name: 'Add' }))

    expect(await screen.findByRole('alert')).toHaveTextContent("You can't give the permission users.delete")
    expect(screen.queryByRole('button', { name: 'Remove permission users.delete' })).not.toBeInTheDocument()
    expect(onOwnAccessChanged).not.toHaveBeenCalled()
  })

  it('keeps the form open until the api has answered, otherwise nobody sees why it refuses', async () => {
    const user = userEvent.setup()
    let answer = () => {}
    const waiting = new Promise<void>((resolve) => (answer = resolve))
    loadChangingRole()
    server.use(
      http.put('/api/v1/roles/r1/permissions/users.delete', async () => {
        await waiting
        return HttpResponse.json({ detail: "You can't give this" }, { status: 403 })
      }),
    )
    renderDetails()

    const open = await screen.findByRole('button', { name: 'Add permission' })
    await user.click(open)
    await user.click(screen.getByRole('combobox', { name: 'Permission' }))
    await user.click(await screen.findByRole('option', { name: /^users.delete/ }))
    await user.click(screen.getByRole('button', { name: 'Add' }))
    await user.click(open)
    answer()

    expect(await screen.findByRole('alert')).toHaveTextContent("You can't give this")
    await user.click(open)
    expect(screen.queryByRole('combobox')).not.toBeInTheDocument()
  })

  it('removes a permission after a question that says who loses it', async () => {
    const user = userEvent.setup()
    const requests = loadChangingRole()
    renderDetails()

    await user.click(await screen.findByRole('button', { name: 'Remove permission people.read' }))
    expect(screen.getByText('Remove the permission people.read from Support? Users who only have it from this role lose it.')).toHaveFocus()
    await user.click(screen.getByRole('button', { name: 'Cancel' }))
    expect(screen.getByRole('button', { name: 'Remove permission people.read' })).toHaveFocus()
    expect(requests).toEqual([])
    await user.keyboard('{Enter}')
    await user.click(screen.getByRole('button', { name: 'Remove' }))

    await vi.waitFor(() => expect(screen.queryByRole('button', { name: 'Remove permission people.read' })).not.toBeInTheDocument())
    expect(requests).toEqual(['delete people.read'])
    expect(screen.queryByText(/^Remove the permission/)).not.toBeInTheDocument()
    expect(screen.getByRole('heading', { name: 'Permissions' })).toHaveFocus()
  })

  it('asks one question at a time, and none while the api still answers one', async () => {
    const user = userEvent.setup()
    let answer = () => {}
    const waiting = new Promise<void>((resolve) => (answer = resolve))
    load()
    server.use(
      http.delete('/api/v1/roles/r1', async () => {
        await waiting
        return HttpResponse.json({ detail: 'There are users who have it' }, { status: 409 })
      }),
    )
    renderDetails()

    await user.click(await screen.findByRole('button', { name: 'Remove permission people.read' }))
    await user.click(screen.getByRole('button', { name: 'Delete role' }))
    expect(screen.queryByText(/^Remove the permission/)).not.toBeInTheDocument()
    expect(screen.getByText('Delete the role Support?')).toHaveFocus()
    await user.click(screen.getByRole('button', { name: 'Delete' }))
    await user.click(screen.getByRole('button', { name: 'Remove permission users.read' }))
    expect(screen.queryByText(/^Remove the permission/)).not.toBeInTheDocument()
    answer()

    expect(await screen.findByRole('alert')).toHaveTextContent('There are users who have it')
    expect(screen.getByText('Delete the role Support?')).toBeInTheDocument()
    await user.click(screen.getByRole('button', { name: 'Remove permission users.read' })) // now it is possible, without the error of the other one
    expect(screen.getByText(/^Remove the permission users.read/)).toBeInTheDocument()
    expect(screen.queryByRole('alert')).not.toBeInTheDocument()
  })

  it.each([
    ['people.read', 'Permissions', ['Users', 'Roles']],
    ['roles.read', 'No access', ['People', 'Users']],
  ])('updates the menu and the page after removing %s from a role that the user has, and continues at "%s"', async (permission, heading, menu) => {
    const user = userEvent.setup()
    let permissions = ['people.read', 'roles.manage', 'roles.read', 'users.read'] // the user has them all from this role
    server.use(
      http.get('/api/v1/me', () => HttpResponse.json({ ...userWithPermission, permissions })),
      http.get('/api/v1/roles/r1', () => (permissions.includes('roles.read') ? HttpResponse.json({ ...role, permissions }) : HttpResponse.json({}, { status: 403 }))),
      http.delete('/api/v1/roles/r1/permissions/:permission', ({ params }) => {
        permissions = permissions.filter((x) => x !== params.permission)
        return new HttpResponse(null, { status: 204 })
      }),
    )
    renderPage(<App />, '/roles/r1')

    await user.click(await screen.findByRole('button', { name: `Remove permission ${permission}` }))
    await user.click(screen.getByRole('button', { name: 'Remove' }))

    await vi.waitFor(() => expect(within(screen.getByRole('navigation', { name: 'Main' })).getAllByRole('link').map((x) => x.textContent)).toEqual(menu))
    const shown = await screen.findByRole('heading', { name: heading })
    await vi.waitFor(() => expect(shown).toHaveFocus())
  })

  it('has no button to change it without the permission to manage roles', async () => {
    load()

    renderDetails(['users.delete', 'people.delete'])

    expect(await screen.findByRole('heading', { name: 'Support' })).toBeInTheDocument()
    expect(changeButtons()).toEqual([])
  })
})
