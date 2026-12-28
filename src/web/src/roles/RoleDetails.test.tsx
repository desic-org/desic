import { screen, within } from '@testing-library/react'
import userEvent, { type UserEvent } from '@testing-library/user-event'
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

const noUsers = { items: [], startIndex: 0, totalCount: 0 }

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
    expect(within(screen.getByRole('table', { name: 'Permissions' })).getAllByRole('row').map((x) => x.textContent)).toEqual(['PermissionChange', 'people.read', 'users.read'])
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
    [{}, ['users.read-access', 'users.read'], '/users?roleId=r1'],
    [{ isSystem: true }, ['users.read-access', 'users.read'], '/users?roleId=r1'],
    [{}, ['users.read-access'], undefined],
    [{}, ['users.read', 'users.manage-access', 'roles.manage'], undefined],
    [{ deleted }, ['users.read-access', 'users.read'], undefined], // the filter finds nobody
  ])('links a role with %j to the users who have it, for a user with %j: %s', async (values, permissions, address) => {
    load({ name: 'R&D team', ...values })
    server.use(http.get('/api/v1/users', () => HttpResponse.json(noUsers)))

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

  it('has no button to change it without the permission to manage roles', async () => {
    load()

    renderDetails(['users.delete', 'people.delete'])

    expect(await screen.findByRole('heading', { name: 'Support' })).toBeInTheDocument()
    expect(changeButtons()).toEqual([])
  })

  const who = (...names: string[]) => names.map((username) => ({ id: `u-${username}`, username }))

  // a small api with one role and the users who have it, which refuses a change that is based on an older version
  function start({ left, permissions = ['roles.manage', 'roles.read', 'roles.read-deleted', 'users.read', 'users.read-access'], users = who('ada') }: { left?: string[]; permissions?: string[]; users?: ReturnType<typeof who> } = {}) {
    const requests: string[] = []
    const state = { deleted: undefined as object | undefined, mine: permissions, name: role.name, permissions: role.permissions, total: undefined as number | undefined, users, version: 1 }
    server.use(
      http.get('/api/v1/me', () => HttpResponse.json({ ...userWithPermission, permissions: state.mine })),
      http.get('/api/v1/roles', () => HttpResponse.json({ items: [], startIndex: 0, totalCount: 0 })),
      http.get('/api/v1/roles/r1', ({ request }) => {
        if ((new URL(request.url).searchParams.get('Deleted') === 'Only') !== (state.deleted !== undefined)) return HttpResponse.json({ detail: 'Not found' }, { status: 404 })
        return HttpResponse.json({ ...role, deleted: state.deleted, name: state.name, permissions: state.permissions }, { headers: { ETag: `"${state.version}"` } })
      }),
      http.get('/api/v1/users', ({ request }) => {
        requests.push(`users${new URL(request.url).search}`)
        return HttpResponse.json({ items: state.users, startIndex: 0, totalCount: state.total ?? state.users.length })
      }),
      http.get('/api/v1/permissions', () => {
        requests.push('permissions')
        return HttpResponse.json({ items: ['people.read', 'users.read', 'users.update', 'users.delete'].map((key) => ({ description: `About ${key}`, key })) })
      }),
      http.post('/api/v1/roles/r1/permissions/changes', async ({ request }) => {
        const { addPermissions, removePermissions } = (await request.json()) as Record<'addPermissions' | 'removePermissions', string[]>
        const etag = request.headers.get('If-Match')
        requests.push(`${etag} +${addPermissions.join()} -${removePermissions.join()}`)
        if (addPermissions.includes('users.delete')) return HttpResponse.json({ detail: "You can't give the permission users.delete" }, { status: 403 })
        if (state.deleted) return HttpResponse.json({}, { status: 404 })
        if (etag !== `"${state.version}"`) return HttpResponse.json({}, { status: 412 })
        state.permissions = [...state.permissions, ...addPermissions].filter((x) => !removePermissions.includes(x))
        state.version++
        if (left) state.mine = left
        return new HttpResponse(null, { status: 204 })
      }),
    )
    renderPage(<App />, '/roles/r1')
    const change = (changes: Partial<typeof state>) => Object.assign(state, { version: state.version + 1 }, changes) // what someone else does in the meantime
    return { change, requests, saves: () => requests.filter((x) => x.startsWith('"')), state }
  }

  const rows = () => within(screen.getByRole('table', { name: 'Permissions' })).getAllByRole('row').slice(1).map((row) => within(row).getAllByRole('cell').map((cell) => cell.textContent))
  const click = async (user: UserEvent, name: string) => user.click(await screen.findByRole('button', { name }))
  const save = (user: UserEvent) => click(user, 'Save')
  const findMessage = async (text: string) => expect(await screen.findByText(text)).toHaveRole('alert')
  const count = () => screen.getAllByRole('status').at(-1)!.textContent // the first one is of "Copy id"

  async function mark(user: UserEvent, permission: string) {
    if (!screen.queryByRole('combobox', { name: 'Permission' })) await click(user, 'Add permission')
    await user.click(screen.getByRole('combobox', { name: 'Permission' }))
    await user.click(await screen.findByRole('option', { name: new RegExp(`^${permission}`) }))
  }

  it('marks permissions to add and to remove, and saves them in one request', async () => {
    const user = userEvent.setup()
    const { requests, saves } = start()

    const open = await screen.findByRole('button', { name: 'Add permission' })
    expect(open).toHaveAttribute('aria-expanded', 'false')
    expect(requests).not.toContain('permissions') // the ones to choose from are only needed now
    await click(user, 'Remove permission people.read')
    expect(screen.getByRole('button', { name: 'Undo permission people.read' })).toHaveFocus()
    await user.click(open)
    const field = screen.getByRole('combobox', { name: 'Permission' })
    expect(field).toHaveFocus()
    await mark(user, 'users.update')
    expect(field).toHaveFocus()
    await user.click(field)
    expect(screen.getAllByRole('option').map((x) => x.textContent)).toEqual(['Choose...', 'people.readAbout people.readAlready given', 'users.readAbout users.readAlready given', 'users.updateAbout users.updateAlready given', 'users.deleteAbout users.delete'])
    await user.keyboard('{Escape}')

    expect(rows()).toEqual([['users.update', 'UndoWill be added'], ['people.read', 'UndoWill be removed'], ['users.read', '']])
    expect(count()).toBe('Not saved yet: 1 permission to add, 1 permission to remove')
    expect(saves()).toEqual([])
    await save(user)

    await vi.waitFor(() => expect(rows()).toEqual([['users.read', ''], ['users.update', '']]))
    expect(saves()).toEqual(['"1" +users.update -people.read'])
    expect(screen.getByRole('heading', { level: 1 })).toHaveFocus()
    expect(count()).toBe('Saved')
    expect(field).not.toBeInTheDocument()
  })

  it('undoes one mark and all of them', async () => {
    const user = userEvent.setup()
    start()

    await mark(user, 'users.update')
    await click(user, 'Undo permission users.update')
    expect(screen.getByRole('heading', { name: 'Permissions' })).toHaveFocus()
    await click(user, 'Remove permission people.read')
    await click(user, 'Undo all')
    expect(rows()).toEqual([['people.read', ''], ['users.read', '']])
    await click(user, 'Close')
    expect(screen.getByRole('button', { name: 'Add permission' })).toHaveFocus()
  })

  it('shows the message of the api for a permission that the user does not have, and keeps the marks', async () => {
    const user = userEvent.setup()
    start()
    await click(user, 'Remove permission people.read')
    await mark(user, 'users.delete')

    await save(user)

    expect(await screen.findByRole('alert')).toHaveTextContent("You can't give the permission users.delete")
    expect(rows()).toEqual([['users.delete', 'UndoWill be added'], ['people.read', 'UndoWill be removed'], ['users.read', '']])
  })

  it.each([
    [who(), 'No user has this role'],
    [who('ada'), '1 user has this role'],
    [who('ada', 'grace'), '2 users have this role'],
  ])('says how many users have the role: %j', async (users, text) => {
    const { requests } = start({ users })
    expect(await screen.findByText(text)).toBeInTheDocument()
    expect(requests).toEqual(['users?Count=100&IncludeTotalCount=true&RoleId=r1'])
  })

  it.each([[['users.read']], [['users.read-access']]])('says that the user can not see how many users have the role with only %j, and saves without them', async (permissions) => {
    const user = userEvent.setup()
    const { requests, saves } = start({ permissions: ['roles.manage', 'roles.read', ...permissions] })

    expect(await screen.findByText("You can't see how many users have this role")).toBeInTheDocument()
    await mark(user, 'users.update')
    await save(user)

    await vi.waitFor(() => expect(saves()).toHaveLength(1))
    expect(requests.filter((x) => x.startsWith('users'))).toEqual([])
  })

  it('does not say it for a deleted role', async () => {
    server.use(http.get('/api/v1/roles/r1', ({ request }) => (new URL(request.url).searchParams.get('Deleted') === 'Only' ? HttpResponse.json({ ...role, deleted }) : HttpResponse.json({}, { status: 404 }))))
    renderDetails()
    expect(await screen.findByText(/^Deleted on/)).toBeInTheDocument()
    expect(screen.queryByText(/have this role/)).not.toBeInTheDocument()
  })

  it.each([
    ['someone new has it', who('ada'), who('ada', 'grace'), '“grace” has this role now too.', '2 users have this role'],
    ['someone new has it and another one lost it', who('ada'), who('grace'), '“grace” has this role now too.', '1 user has this role'],
    ['more than five new users have it', who('ada'), who('a1', 'a2', 'a3', 'a4', 'a5', 'a6', 'ada'), '6 users have this role now too.', '7 users have this role'],
  ])('saves nothing at first when %s, but does the next time', async (_, before, after, message, text) => {
    const user = userEvent.setup()
    const { saves, state } = start({ users: before })
    await screen.findByText(/ha(s|ve) this role$/)
    await mark(user, 'users.update')
    state.users = after

    await save(user)

    await findMessage(`Nothing was saved. ${message} Check who has it and save again.`)
    expect(screen.getByRole('alert')).toHaveFocus()
    expect(screen.getByText(text)).toBeInTheDocument()
    expect(saves()).toEqual([])
    expect(rows()[0]).toEqual(['users.update', 'UndoWill be added'])
    await save(user)
    await vi.waitFor(() => expect(saves()).toEqual(['"1" +users.update -']))
  })

  it.each([
    ['the total went up', who('ada'), undefined, 101, '100 users have this role now too.'],
    ['the total went up by one', who('ada'), undefined, 2, '1 user has this role now too.'],
    ['the total went up by more than the new one that the api returns', who('ada', 'grace'), undefined, 3, '2 users have this role now too.'],
    ['another one has it of more users than the api returns', who('grace'), 101, 101, 'The users with this role have changed.'],
  ])('also saves nothing when %s', async (_, after, before, total, message) => {
    const user = userEvent.setup()
    const { saves, state } = start()
    state.total = before
    await screen.findByText(/ha(s|ve) this role$/)
    await mark(user, 'users.update')
    Object.assign(state, { total, users: after })

    await save(user)

    await findMessage(`Nothing was saved. ${message} Check who has it and save again.`)
    expect(saves()).toEqual([])
  })

  it('saves right away when someone lost the role, or when permissions are only removed', async () => {
    const user = userEvent.setup()
    const { requests, saves, state } = start({ users: who('ada', 'grace') })
    await screen.findByText('2 users have this role')
    await mark(user, 'users.update')
    state.users = who('ada')
    await save(user)
    await vi.waitFor(() => expect(saves()).toEqual(['"1" +users.update -']))
    expect(await screen.findByText('1 user has this role')).toBeInTheDocument()

    state.users = who('ada', 'grace')
    const count = requests.filter((x) => x.startsWith('users')).length
    await click(user, 'Remove permission people.read')
    await save(user)
    await vi.waitFor(() => expect(saves()).toEqual([expect.anything(), '"2" + -people.read']))
    expect(requests.filter((x) => x.startsWith('users'))).toHaveLength(count)
  })

  it('saves nothing when the users can not be loaded, and then first shows how many there are', async () => {
    const user = userEvent.setup()
    const { saves } = start()
    server.use(http.get('/api/v1/users', () => HttpResponse.json({ detail: 'Try later' }, { status: 500 }), { once: true }))
    expect(await screen.findByText(/^The users with this role couldn't be loaded. Try later/)).toHaveRole('alert')
    server.use(http.get('/api/v1/users', () => HttpResponse.json({ detail: 'Still not' }, { status: 500 }), { once: true }))
    await mark(user, 'users.update')

    await save(user)
    expect(await screen.findByText('Still not')).toHaveRole('alert')
    expect(rows()[0]).toEqual(['users.update', 'UndoWill be added'])
    await save(user)
    await findMessage('Nothing was saved. 1 user has this role. Check who has it and save again.')
    expect(saves()).toEqual([])
    await save(user)
    await vi.waitFor(() => expect(saves()).toHaveLength(1))
  })

  it('waits with adding until it is known who has the role', async () => {
    const user = userEvent.setup()
    let answer = () => {}
    const waiting = new Promise<void>((resolve) => (answer = resolve))
    start()
    server.use(http.get('/api/v1/users', async () => { await waiting; return undefined }))

    await click(user, 'Remove permission people.read')
    expect(screen.getByRole('button', { name: 'Save' })).toBeEnabled()
    await mark(user, 'users.update')
    expect(screen.getByRole('button', { name: 'Save' })).toBeDisabled()
    answer()
    await vi.waitFor(() => expect(screen.getByRole('button', { name: 'Save' })).toBeEnabled())
  })

  it('names what someone else changed in the meantime, keeps the marks that are left, and then saves them', async () => {
    const user = userEvent.setup()
    const { change, saves } = start()
    await click(user, 'Remove permission people.read')
    await mark(user, 'users.update')
    change({ permissions: ['countries.read', 'users.read'] })

    await save(user)

    await findMessage('Someone else changed this in the meantime: “countries.read” was added, “people.read” was removed. Check your changes and save again.')
    expect(rows()).toEqual([['users.update', 'UndoWill be added'], ['countries.read', ''], ['users.read', '']])
    await save(user)
    await vi.waitFor(() => expect(saves()).toEqual(['"1" +users.update -people.read', '"2" +users.update -']))
  })

  // two names can be exchanged on purpose, so that someone gives more to another role than they think
  it('drops all marks when the role got another name', async () => {
    const user = userEvent.setup()
    const { change } = start()
    await mark(user, 'users.update')
    change({ name: 'Owners' })

    await save(user)

    await findMessage('Nothing was saved, and your changes are gone: “Support” is now called “Owners”.')
    expect(rows()).toEqual([['people.read', ''], ['users.read', '']])
  })

  it.each([true, false])('drops the marks when someone else deleted the role, and then leaves without a question (can see deleted roles: %s)', async (canReadDeleted) => {
    const user = userEvent.setup()
    const { change } = start({ permissions: ['roles.manage', 'roles.read', ...(canReadDeleted ? ['roles.read-deleted'] : [])] })
    await click(user, 'Remove permission people.read')
    change({ deleted })

    await save(user)

    await findMessage('Nothing was saved, and your changes are gone: “Support” was deleted.')
    if (canReadDeleted) expect(await screen.findByText(/^Deleted on/)).toBeInTheDocument()
    expect(screen.queryByRole('button', { name: /^(Save|Undo|Remove)/ })).not.toBeInTheDocument()
    await user.click(within(screen.getByRole('navigation', { name: 'Breadcrumb' })).getByRole('link', { name: 'Roles' }))
    expect(window.location.pathname).toBe('/roles')
  })

  it('asks before the page is left with marks, but not after deleting the role', async () => {
    const user = userEvent.setup()
    start()
    server.use(http.delete('/api/v1/roles/r1', () => new HttpResponse(null, { status: 204 })))
    await click(user, 'Remove permission people.read')

    await user.click(screen.getByRole('link', { name: 'Edit' }))
    expect(screen.getByText("You have changes that aren't saved. Leave this page?")).toHaveFocus()
    await click(user, 'Stay')
    expect(rows()).toEqual([['people.read', 'UndoWill be removed'], ['users.read', '']])
    await click(user, 'Delete role')
    await click(user, 'Delete')

    await vi.waitFor(() => expect(window.location.pathname).toBe('/roles'))
    expect(screen.queryByText(/^You have changes/)).not.toBeInTheDocument()
  })

  it.each([
    ['people.read', 'Permissions', ['Roles', 'Users']],
    ['roles.read', 'No access', ['People', 'Users']],
  ])('updates the menu and the page after removing %s from a role that the user has, and continues at "%s"', async (permission, heading, menu) => {
    const user = userEvent.setup()
    const permissions = ['people.read', 'roles.manage', 'roles.read', 'users.read'] // the user has them all from this role
    const { state } = start({ left: permissions.filter((x) => x !== permission), permissions })
    state.permissions = permissions

    await click(user, `Remove permission ${permission}`)
    await save(user)

    await vi.waitFor(() => expect(within(screen.getByRole('navigation', { name: 'Main' })).getAllByRole('link').map((x) => x.textContent)).toEqual(menu))
    expect(await screen.findByRole('heading', { name: heading })).toBeInTheDocument()
    await vi.waitFor(() => expect(screen.getByRole('heading', { level: 1 })).toHaveFocus())
  })
})
