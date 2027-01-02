import { act, fireEvent, screen, within } from '@testing-library/react'
import userEvent, { type UserEvent } from '@testing-library/user-event'
import { http, HttpResponse } from 'msw'
import { describe, expect, it, vi } from 'vitest'
import App from '../app/App'
import { userWithPermission } from '../test/data'
import { go, renderPage } from '../test/renderPage'
import { server } from '../test/server'

const support = { id: 'r1', name: 'Support', permissions: ['people.read', 'users.read'] }
const editors = { id: 'r2', name: 'Editors', permissions: ['people.update', 'users.read'] }
const all = ['roles.read', 'users.manage-access', 'users.read', 'users.read-access']
const leaveText = "You have changes that aren't saved. Leave this page?"

interface Options {
  direct?: string[]
  id?: string // of the user, as it is in the address
  left?: string[] // the own permissions after saving
  own?: boolean // whether this is the signed-in user
  permissions?: string[]
  roles?: (typeof support)[]
}

// a small api with the access of one user, which refuses a change that is based on an older version
function start({ direct = ['countries.read', 'people.read'], id = '1', left, own = false, permissions = all, roles = [support] }: Options = {}) {
  const requests: string[] = []
  const state = { direct, mine: permissions, others: [support, editors], roles, username: 'ada.lovelace', version: 1 }
  const problem = (status: number, detail: string, errors?: object) => HttpResponse.json({ detail, errors }, { status })
  server.use(
    http.get('/api/v1/me', () => HttpResponse.json({ ...userWithPermission, id: own ? id.toLowerCase() : '9', permissions: state.mine })),
    http.get(`/api/v1/users/${id}/access`, () => {
      const permissions = [...new Set([...state.direct, ...state.roles.flatMap((x) => x.permissions)])].sort()
      return HttpResponse.json({ directPermissions: state.direct, permissions, roles: state.roles, username: state.username }, { headers: { ETag: `"${state.version}"` } })
    }),
    http.get('/api/v1/roles', ({ request }) => {
      const { search, searchParams } = new URL(request.url)
      requests.push(`roles${search}`)
      const items = state.others.filter((role) => role.name.toLowerCase().includes((searchParams.get('NameContains') ?? '').toLowerCase()))
      return HttpResponse.json({ items, startIndex: 0, totalCount: items.length })
    }),
    http.get('/api/v1/roles/:role', ({ params }) => {
      const role = state.others.find((x) => x.id === params.role)
      return role ? HttpResponse.json(role) : problem(404, `Role with id '${String(params.role)}' was not found`)
    }),
    http.get('/api/v1/permissions', () => {
      requests.push('permissions')
      return HttpResponse.json({ items: ['countries.read', 'users.delete', 'users.read'].map((key) => ({ description: `About ${key}`, key })) })
    }),
    http.post(`/api/v1/users/${id}/access/changes`, async ({ request }) => {
      const body = (await request.json()) as Record<'addPermissions' | 'addRoleIds' | 'removePermissions' | 'removeRoleIds', string[]>
      const etag = request.headers.get('If-Match')
      requests.push(`${etag} +${[...body.addRoleIds, ...body.addPermissions].join()} -${[...body.removeRoleIds, ...body.removePermissions].join()}`)
      if (body.addPermissions.includes('users.delete')) return problem(403, 'Only users who have the same permissions can give them to others, missing: users.delete')
      if (etag !== `"${state.version}"`) return problem(412, 'Changed')
      state.roles = [...state.others.filter((x) => body.addRoleIds.includes(x.id)), ...state.roles.filter((x) => !body.removeRoleIds.includes(x.id))]
      state.direct = [...state.direct, ...body.addPermissions].filter((x) => !body.removePermissions.includes(x))
      state.version++
      if (left) state.mine = left
      return new HttpResponse(null, { status: 204 })
    }),
  )
  renderPage(<App />, `/users/${id}/access`)
  // what someone else does in the meantime
  const change = (changes: Partial<typeof state>) => Object.assign(state, { version: state.version + 1 }, changes)
  return { change, requests, saves: () => requests.filter((x) => x.startsWith('"')), state }
}

// the text of the cells of each row, without the button and what it says for screen readers
const rows = (table: string) =>
  within(screen.getByRole('table', { name: table })).getAllByRole('row').slice(1).map((row) => within(row).getAllByRole('cell').map((cell) => cell.textContent.replace(/^Undo(?=.)/, 'Undo: ')))
const button = (name: string | RegExp) => screen.getByRole('button', { name })
const buttons = () => screen.queryAllByRole('button', { name: /^(Remove|Undo) (role|direct)/ }).map((x) => x.getAttribute('aria-label'))
const click = async (user: UserEvent, name: string) => user.click(await screen.findByRole('button', { name }))
const findMessage = async (text: string | RegExp) => expect(await screen.findByText(text)).toHaveRole('alert')
const counts = () => screen.getAllByRole('status').map((x) => x.textContent)

async function markRole(user: UserEvent, name: string) {
  if (!screen.queryByRole('combobox', { name: 'Role' })) await click(user, 'Add role')
  await user.click(screen.getByRole('combobox', { name: 'Role' }))
  await user.click(await screen.findByRole('option', { name }))
  await screen.findByRole('button', { name: `Undo role ${name}` })
}

async function markPermission(user: UserEvent, name: string) {
  if (!screen.queryByRole('combobox', { name: 'Permission' })) await click(user, 'Add permission')
  await user.click(screen.getByRole('combobox', { name: 'Permission' }))
  await user.click(await screen.findByRole('option', { name: new RegExp(`^${name}`) }))
}

describe('UserAccess', () => {
  it('shows the roles, and every permission with where it comes from; only roles and direct permissions can be removed', async () => {
    const { requests } = start({ roles: [editors, support] })

    expect(await screen.findByRole('heading', { name: 'Access of ada.lovelace', level: 1 })).toBeInTheDocument()
    expect(rows('Roles')).toEqual([['Editors', ''], ['Support', '']])
    expect(screen.getByRole('link', { name: 'Support' })).toHaveAttribute('href', '/roles/r1')
    expect(rows('Permissions')).toEqual([
      ['countries.read', '[Direct]', ''],
      ['people.read', '[Direct], Support', ''],
      ['people.update', 'Editors', ''],
      ['users.read', 'Editors, Support', ''],
    ])
    expect(buttons()).toEqual(['Remove role Editors', 'Remove role Support', 'Remove direct permission countries.read', 'Remove direct permission people.read'])
    const path = within(screen.getByRole('navigation', { name: 'Breadcrumb' }))
    expect(path.getByRole('link', { name: 'Users' })).toHaveAttribute('href', '/users')
    expect(path.getByRole('link', { name: 'ada.lovelace' })).toHaveAttribute('href', '/users/1')
    expect(screen.queryByRole('button', { name: 'Save' })).not.toBeInTheDocument()
    expect(requests).toEqual([]) // the lists to choose from are only needed when adding something
  })

  it('has no trash can for a permission of a role that is called [Direct], which also looks different', async () => {
    start({ roles: [{ ...support, name: '[Direct]' }] })

    await screen.findByRole('table', { name: 'Permissions' })
    expect(rows('Permissions')).toEqual([['countries.read', '[Direct]', ''], ['people.read', '[Direct], [Direct]', ''], ['users.read', '[Direct]', '']])
    expect([...document.querySelectorAll('.direct')].map((x) => x.closest('tr')!.cells[0].textContent)).toEqual(['countries.read', 'people.read'])
    expect(buttons()).toEqual(['Remove role [Direct]', 'Remove direct permission countries.read', 'Remove direct permission people.read'])
  })

  it('says that a user has no roles and permissions', async () => {
    start({ direct: [], roles: [] })

    expect(await screen.findAllByText('None')).toHaveLength(2)
    expect(screen.queryByRole('table')).not.toBeInTheDocument()
  })

  it('marks several changes in the tables with what they do together, and saves them in one request', async () => {
    const user = userEvent.setup()
    const { saves } = start({ direct: ['countries.read', 'people.read', 'people.update'] })

    await click(user, 'Remove role Support')
    await markRole(user, 'Editors')
    await click(user, 'Remove direct permission people.read')
    await click(user, 'Remove direct permission people.update')
    await markPermission(user, 'users.read')

    expect(rows('Roles')).toEqual([['Editors', 'Undo: Will be added'], ['Support', 'Undo: Will be removed']])
    expect(rows('Permissions')).toEqual([
      ['countries.read', '[Direct]', ''],
      ['people.read', '[Direct] (will be removed), Support (will be removed)', 'Undo: Will be removed'],
      ['people.update', '[Direct] (will be removed), Editors (will be added)', 'Undo: Direct will be removed'], // stays, only from somewhere else
      ['users.read', '[Direct] (will be added), Editors (will be added), Support (will be removed)', 'Undo: Direct will be added'],
    ])
    expect(counts()).toEqual(['Not saved yet: 1 role to add, 1 role to remove, 1 direct permission to add, 2 direct permissions to remove'])
    expect(saves()).toEqual([])
    await click(user, 'Save')

    await vi.waitFor(() => expect(rows('Roles')).toEqual([['Editors', '']]))
    expect(rows('Permissions')).toEqual([['countries.read', '[Direct]', ''], ['people.update', 'Editors', ''], ['users.read', '[Direct], Editors', '']])
    expect(saves()).toEqual(['"1" +r2,users.read -r1,people.read,people.update'])
    expect(screen.getByRole('heading', { level: 1 })).toHaveFocus()
    expect(counts()).toEqual(['Saved'])
    expect(screen.queryByRole('button', { name: 'Save' })).not.toBeInTheDocument()
    expect(screen.queryByRole('combobox')).not.toBeInTheDocument()

    // with the ETag of what is there now
    await click(user, 'Remove role Editors')
    await click(user, 'Save')
    await vi.waitFor(() => expect(saves()).toEqual([expect.anything(), '"2" + -r2']))
    expect(await screen.findByText('None')).toBeInTheDocument()
  })

  it('shows what a marked role gives before the rest, and a permission that the user keeps without a mark', async () => {
    const user = userEvent.setup()
    start()

    await screen.findByRole('button', { name: 'Add role' })
    await markRole(user, 'Editors')

    expect(rows('Permissions')).toEqual([
      ['people.update', 'Editors (will be added)', 'Will be added'],
      ['countries.read', '[Direct]', ''],
      ['people.read', '[Direct], Support', ''],
      ['users.read', 'Editors (will be added), Support', ''],
    ])
    expect(screen.getByRole('link', { name: 'Editors' })).toHaveAttribute('href', '/roles/r2')
  })

  it('keeps the focus on the button of a row, and announces every mark; a row that disappears gives it to the heading', async () => {
    const user = userEvent.setup()
    const { requests } = start()

    await click(user, 'Remove direct permission people.read')
    expect(button('Undo direct permission people.read')).toHaveFocus()
    expect(counts()).toEqual(['Not saved yet: 1 direct permission to remove'])
    await user.keyboard('{Enter}')
    expect(button('Remove direct permission people.read')).toHaveFocus()
    expect(counts()).toEqual([''])

    await markPermission(user, 'users.delete')
    expect(screen.getByRole('combobox', { name: 'Permission' })).toHaveFocus() // to choose the next one
    expect(counts()).toEqual(['Not saved yet: 1 direct permission to add'])
    await click(user, 'Undo direct permission users.delete')
    expect(screen.getByRole('heading', { name: 'Permissions' })).toHaveFocus()
    await markRole(user, 'Editors')
    await click(user, 'Undo role Editors')
    expect(screen.getByRole('heading', { name: 'Roles' })).toHaveFocus()
    expect(rows('Roles')).toEqual([['Support', '']])
    expect(requests.filter((x) => x.startsWith('"'))).toEqual([])
  })

  it('gives the focus to the button of a row that is clicked, which Safari does not do itself', async () => {
    start()

    fireEvent.click(await screen.findByRole('button', { name: 'Remove role Support' })) // doesn't move the focus, unlike user.click

    expect(button('Undo role Support')).toHaveFocus()
  })

  it('does not undo a mark with the second click of a double click', async () => {
    const user = userEvent.setup()
    start()
    await user.dblClick(await screen.findByRole('button', { name: 'Remove role Support' }))
    expect(rows('Roles')).toEqual([['Support', 'Undo: Will be removed']])
  })

  it('undoes everything at once', async () => {
    const user = userEvent.setup()
    start()

    await click(user, 'Remove role Support')
    await click(user, 'Remove direct permission countries.read')
    await click(user, 'Undo all')

    expect(buttons()).toEqual(['Remove role Support', 'Remove direct permission countries.read', 'Remove direct permission people.read'])
    expect(screen.queryByRole('button', { name: 'Save' })).not.toBeInTheDocument()
    expect(screen.getByRole('heading', { level: 1 })).toHaveFocus()
  })

  it('finds a role with the api while typing, and stays open to mark another one', async () => {
    const user = userEvent.setup()
    const { requests } = start()

    const open = await screen.findByRole('button', { name: 'Add role' })
    expect(open).toHaveAttribute('aria-expanded', 'false')
    await user.click(open)
    expect(open).toHaveAttribute('aria-expanded', 'true')
    const field = screen.getByRole('combobox', { name: 'Role' })
    expect(field).toHaveFocus()
    expect(requests).toEqual([]) // nothing before the field is opened
    await user.click(field)
    await vi.waitFor(() => expect(screen.getAllByRole('option').map((x) => x.textContent)).toEqual(['Choose...', 'SupportAlready given', 'Editors']))
    await user.keyboard('ditor') // not the start of a word
    await vi.waitFor(() => expect(screen.getAllByRole('option').map((x) => x.textContent)).toEqual(['Editors']))
    await user.keyboard('{Enter}')

    await vi.waitFor(() => expect(rows('Roles')).toEqual([['Editors', 'Undo: Will be added'], ['Support', '']]))
    expect(requests).toEqual(['roles?Count=100&IncludeTotalCount=true&OrderBy=NameMatch&OrderBy=Name', 'roles?Count=100&IncludeTotalCount=true&OrderBy=NameMatch&OrderBy=Name&NameContains=ditor'])
    expect(field).toHaveFocus()
    expect(field).toHaveValue('Choose...')
    await click(user, 'Close')
    expect(field).not.toBeInTheDocument()
    expect(open).toHaveFocus()
  })

  it('never marks a role that the user already has or that is already marked, nor another one instead of it', async () => {
    const user = userEvent.setup()
    start()

    await screen.findByRole('button', { name: 'Add role' })
    await markRole(user, 'Editors')
    await user.click(screen.getByRole('combobox', { name: 'Role' }))
    await vi.waitFor(() => expect(screen.getAllByRole('option').map((x) => x.textContent)).toEqual(['Choose...', 'SupportAlready given', 'EditorsAlready given']))
    await user.keyboard('support')
    await vi.waitFor(() => expect(screen.getAllByRole('option').map((x) => x.textContent)).toEqual(['SupportAlready given']))
    await user.keyboard('{Enter}')

    expect(rows('Roles')).toEqual([['Editors', 'Undo: Will be added'], ['Support', '']])
  })

  it('has one field at a time', async () => {
    const user = userEvent.setup()
    start()

    await click(user, 'Add role')
    await click(user, 'Add permission')

    expect(screen.getByRole('combobox', { name: 'Permission' })).toHaveFocus()
    expect(screen.queryByRole('combobox', { name: 'Role' })).not.toBeInTheDocument()
  })

  it('says why a role could not be marked, until the next one is chosen', async () => {
    const user = userEvent.setup()
    start()
    server.use(http.get('/api/v1/roles/r2', () => HttpResponse.json({ detail: 'Try later' }, { status: 500 }), { once: true }), http.get('/api/v1/roles/r2', () => HttpResponse.json({}, { status: 404 }), { once: true }))

    await click(user, 'Add role')
    for (const reason of ['Try later', "It doesn't exist anymore."]) {
      await user.click(screen.getByRole('combobox', { name: 'Role' }))
      await user.click(await screen.findByRole('option', { name: 'Editors' }))
      expect(await screen.findByText(`“Editors” isn't marked. ${reason}`)).toHaveRole('alert')
      expect(rows('Roles')).toEqual([['Support', '']])
    }
    await markRole(user, 'Editors')
    expect(screen.queryByRole('alert')).not.toBeInTheDocument()
  })

  it.each(['Close', 'Add role', 'Add permission', 'Undo all', 'Save'])('no longer says why a role could not be marked after "%s"', async (name) => {
    const user = userEvent.setup()
    const { saves } = start()
    server.use(http.get('/api/v1/roles/r2', () => HttpResponse.json({ detail: 'Try later' }, { status: 500 })))
    await click(user, 'Remove role Support')
    await click(user, 'Add role')
    await user.click(screen.getByRole('combobox', { name: 'Role' }))
    await user.click(await screen.findByRole('option', { name: 'Editors' }))
    await findMessage("“Editors” isn't marked. Try later")

    await click(user, name)

    if (name === 'Save') await vi.waitFor(() => expect(saves()).toHaveLength(1))
    await vi.waitFor(() => expect(screen.queryByText(/isn't marked/)).not.toBeInTheDocument())
  })

  it('waits with saving for a role that is still loading, and "Undo all" cancels it', async () => {
    const user = userEvent.setup()
    let answer = () => {}
    const waiting = new Promise<void>((resolve) => (answer = resolve))
    start()
    server.use(http.get('/api/v1/roles/r2', async () => { await waiting; return undefined }))

    await click(user, 'Remove role Support')
    await click(user, 'Add role')
    await user.click(screen.getByRole('combobox', { name: 'Role' }))
    await user.click(await screen.findByRole('option', { name: 'Editors' }))
    expect(button('Save')).toBeDisabled()
    await click(user, 'Undo all')
    await act(async () => { answer(); await new Promise((resolve) => setTimeout(resolve, 50)) })

    expect(rows('Roles')).toEqual([['Support', '']])
    await click(user, 'Remove role Support')
    expect(button('Save')).toBeEnabled()
  })

  it('keeps the marks when the api refuses them, and says why', async () => {
    const user = userEvent.setup()
    const { requests, saves } = start()

    await click(user, 'Remove role Support')
    await markPermission(user, 'users.delete')
    expect(requests).toContain('permissions')
    await click(user, 'Save')

    expect(await screen.findByRole('alert')).toHaveTextContent('missing: users.delete')
    expect(button('Save')).toHaveFocus()
    expect(rows('Roles')).toEqual([['Support', 'Undo: Will be removed']])
    await click(user, 'Undo direct permission users.delete')
    expect(screen.queryByRole('alert')).not.toBeInTheDocument() // it was about the earlier attempt
    await click(user, 'Save')
    await vi.waitFor(() => expect(saves()).toEqual(['"1" +users.delete -r1', '"1" + -r1']))
  })

  it('can not mark or save anything while it is saving, and until the page has loaded again', async () => {
    const user = userEvent.setup()
    const answers: (() => void)[] = []
    const wait = async () => { await new Promise<void>((resolve) => answers.push(resolve)); return undefined }
    const { saves } = start()
    await click(user, 'Remove role Support')
    await markPermission(user, 'users.read')
    server.use(http.post('/api/v1/users/1/access/changes', wait), http.get('/api/v1/users/1/access', wait))

    await click(user, 'Save')
    for (let request = 0; request < 2; request++) { // the one that saves, and the one that loads the page again
      await vi.waitFor(() => expect(answers).toHaveLength(1))
      expect(screen.queryAllByRole('button', { name: /^(Add (role|permission)|Close|Remove|Save|Undo)/ }).filter((x) => !x.matches(':disabled'))).toEqual([])
      if (screen.queryByRole('combobox')) expect(screen.getByRole('combobox')).toBeDisabled()
      await act(async () => { answers.pop()!(); await new Promise((resolve) => setTimeout(resolve, 20)) })
    }

    await vi.waitFor(() => expect(button('Remove direct permission countries.read')).toBeEnabled())
    expect(saves()).toHaveLength(1)
  })

  it('names what someone else changed in the meantime, keeps the marks that are left, and then saves them', async () => {
    const user = userEvent.setup()
    const { change, saves } = start({ roles: [support, editors] })
    await click(user, 'Remove role Support')
    await click(user, 'Remove role Editors')
    await click(user, 'Remove direct permission people.read')
    await markPermission(user, 'users.read')
    change({ direct: ['countries.read', 'users.read', 'users.disable'], roles: [{ ...support, name: 'Helpdesk', permissions: ['people.read'] }] })

    await click(user, 'Save')

    await findMessage('Someone else changed this in the meantime: “Editors” was removed, “Support” is now called “Helpdesk”, the permissions of “Helpdesk” have changed, “users.read” and “users.disable” were added, “people.read” was removed. Check your changes and save again.')
    expect(screen.getByRole('alert')).toHaveFocus()
    expect(rows('Roles')).toEqual([['Helpdesk', 'Undo: Will be removed']])
    expect(counts()).toEqual(['Not saved yet: 1 role to remove'])
    await click(user, 'Save')
    await vi.waitFor(() => expect(saves()).toEqual(['"1" +users.read -r1,r2,people.read', '"2" + -r1']))
    expect(await screen.findByText('None')).toBeInTheDocument()
    expect(screen.queryByRole('alert')).not.toBeInTheDocument()
  })

  it('states a number instead of more than five names', async () => {
    const user = userEvent.setup()
    const { change } = start()
    await click(user, 'Remove role Support')
    change({ direct: ['countries.read', 'people.read', 'a.1', 'a.2', 'a.3', 'a.4', 'a.5', 'a.6'] })
    await click(user, 'Save')
    await findMessage('Someone else changed this in the meantime: 6 direct permissions were added. Check your changes and save again.')
  })

  it('also says that something was changed when it was changed back', async () => {
    const user = userEvent.setup()
    const { change, saves } = start()
    await click(user, 'Remove role Support')
    change({})

    await click(user, 'Save')

    await findMessage('Something was changed and changed back since you opened this page. Check your changes and save again.')
    expect(rows('Roles')).toEqual([['Support', 'Undo: Will be removed']])
    await click(user, 'Save')
    await vi.waitFor(() => expect(saves()).toHaveLength(2))
    expect(await screen.findByText('None')).toBeInTheDocument()
  })

  it('has no marks left when someone else already did everything', async () => {
    const user = userEvent.setup()
    const { change } = start()
    await click(user, 'Remove role Support')
    change({ direct: ['people.read'], roles: [] })

    await click(user, 'Save')

    await findMessage('This was already done. Changed in the meantime: “Support” was removed, “countries.read” was removed.')
    expect(screen.queryByRole('button', { name: 'Save' })).not.toBeInTheDocument()
    await user.click(screen.getByRole('link', { name: 'ada.lovelace' }))
    expect(screen.queryByText(leaveText)).not.toBeInTheDocument()
  })

  // two names can be exchanged on purpose, so that someone gives access to another user than they think
  it('drops all marks when the user got another name', async () => {
    const user = userEvent.setup()
    const { change, saves } = start()
    await click(user, 'Remove role Support')
    await markPermission(user, 'users.read')
    change({ username: 'grace.hopper' })

    await click(user, 'Save')

    await findMessage('Nothing was saved, and your changes are gone: “ada.lovelace” is now called “grace.hopper”.')
    expect(screen.getByRole('heading', { name: 'Access of grace.hopper' })).toBeInTheDocument()
    expect(rows('Roles')).toEqual([['Support', '']])
    expect(screen.queryByRole('button', { name: 'Save' })).not.toBeInTheDocument()
    expect(saves()).toHaveLength(1)
  })

  it('drops the marks when the user was deleted, and then leaves without a question', async () => {
    const user = userEvent.setup()
    start()
    await click(user, 'Remove role Support')
    server.use(...[http.get, http.post].map((method) => method('/api/v1/users/1/access*', () => HttpResponse.json({ detail: "User with id '1' was not found" }, { status: 404 }))), http.post('/api/v1/users/1/access/changes', () => HttpResponse.json({}, { status: 404 })))

    await click(user, 'Save')

    await findMessage('Nothing was saved, and your changes are gone: “ada.lovelace” was deleted.')
    expect(screen.queryByRole('button', { name: 'Save' })).not.toBeInTheDocument()
    await user.click(screen.getByRole('link', { name: 'Users', current: false }))
    expect(window.location.pathname).toBe('/users')
  })

  it('shows the new permissions of a marked role instead of saving, and saves the next time', async () => {
    const user = userEvent.setup()
    const { saves, state } = start()
    await screen.findByRole('button', { name: 'Add role' })
    await markRole(user, 'Editors')
    state.others = [support, { ...editors, permissions: ['people.update', 'users.read', 'users.delete'] }]

    await click(user, 'Save')

    await findMessage('Nothing was saved. The permissions of “Editors” have changed. Check your changes and save again.')
    expect(saves()).toEqual([])
    expect(rows('Permissions')[1]).toEqual(['users.delete', 'Editors (will be added)', 'Will be added'])
    await click(user, 'Save')
    await vi.waitFor(() => expect(saves()).toEqual(['"1" +r2 -']))
  })

  it('drops the mark of a role that got another name, and says both', async () => {
    const user = userEvent.setup()
    const { saves, state } = start()
    await screen.findByRole('button', { name: 'Add role' })
    await markRole(user, 'Editors')
    state.others = [support, { ...editors, name: 'Owners' }]

    await click(user, 'Save')

    await findMessage('Nothing was saved. “Editors” is now called “Owners”, so it is no longer marked.')
    expect(saves()).toEqual([])
    expect(rows('Roles')).toEqual([['Support', '']])
  })

  it.each(['before saving', 'while saving'])('names a marked role that was deleted %s, and keeps the marks', async (moment) => {
    const user = userEvent.setup()
    const { state } = start()
    await click(user, 'Remove role Support')
    await markRole(user, 'Editors')
    if (moment === 'before saving') state.others = [support]
    else server.use(http.post('/api/v1/users/1/access/changes', () => HttpResponse.json({ errors: { 'AddRoleIds[0]': ["The role 'r2' does not exist"] } }, { status: 400 })))

    await click(user, 'Save')

    expect(await screen.findByRole('alert')).toHaveTextContent("“Editors” doesn't exist anymore. Undo it and save again.")
    expect(rows('Roles')).toEqual([['Editors', 'Undo: Will be added'], ['Support', 'Undo: Will be removed']])
  })

  it('saves nothing when a marked role can not be loaded again', async () => {
    const user = userEvent.setup()
    const { saves } = start()
    await screen.findByRole('button', { name: 'Add role' })
    await markRole(user, 'Editors')
    server.use(http.get('/api/v1/roles/r2', () => HttpResponse.json({ detail: 'Try later' }, { status: 500 })))

    await click(user, 'Save')

    expect(await screen.findByRole('alert')).toHaveTextContent('Try later')
    expect(saves()).toEqual([])
    expect(rows('Roles')).toEqual([['Editors', 'Undo: Will be added'], ['Support', '']])
  })

  it('compares what it loads after an error too, also when that was not after saving', async () => {
    const user = userEvent.setup()
    const { change } = start()
    await click(user, 'Remove role Support')
    server.use(http.post('/api/v1/users/1/access/changes', () => HttpResponse.json({}, { status: 412 }), { once: true }), http.get('/api/v1/users/1/access', () => HttpResponse.json({ detail: 'Try later' }, { status: 500 }), { once: true }))
    await click(user, 'Save')
    expect(await screen.findByRole('alert')).toHaveTextContent('Try later')
    expect(button('Save')).toBeDisabled() // there is nothing to compare with
    change({ direct: ['countries.read'] })

    await click(user, 'Try again')

    await findMessage('Someone else changed this in the meantime: “people.read” was removed. Check your changes and save again.')
    expect(button('Save')).toBeEnabled()
  })

  it('asks before the page is left with marks, for a link, the back button and the browser', async () => {
    const user = userEvent.setup()
    start()
    await user.click(await screen.findByRole('link', { name: 'ada.lovelace' }))
    await go('back')
    await click(user, 'Remove role Support')

    await user.click(screen.getByRole('link', { name: 'Profile' }))
    expect(screen.getByText(leaveText)).toHaveFocus()
    await click(user, 'Stay')
    expect(rows('Roles')).toEqual([['Support', 'Undo: Will be removed']])
    expect(fireEvent(window, new Event('beforeunload', { cancelable: true }))).toBe(false)
    await user.click(screen.getByRole('link', { name: 'Profile' }))
    await click(user, 'Leave')
    expect(await screen.findByRole('heading', { name: 'Profile', level: 1 })).toBeInTheDocument()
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
    const user = userEvent.setup()
    const { saves } = start({ permissions: ['users.manage-access', 'users.read', 'users.read-access'] })

    await click(user, 'Remove role Support')
    expect(buttons()).toHaveLength(3)
    expect(screen.queryByRole('button', { name: /^Add/ })).not.toBeInTheDocument()
    expect(screen.queryByRole('link', { name: 'Support' })).not.toBeInTheDocument()
    await click(user, 'Save')
    await vi.waitFor(() => expect(saves()).toEqual(['"1" + -r1']))
  })

  // the api finds the user with capitals in the id too
  it.each(['1', 'A1'])('says that it is about your own access, and then shows that you may no longer see the page, with the id %s', async (id) => {
    const user = userEvent.setup()
    start({ id, left: ['users.read'], own: true })

    await click(user, 'Remove role Support')
    expect(screen.getByText('This is your own access.')).toBeInTheDocument()
    await click(user, 'Save')

    const heading = await screen.findByRole('heading', { name: 'No access' })
    await vi.waitFor(() => expect(heading).toHaveFocus())
    expect(within(screen.getByRole('navigation', { name: 'Main' })).getAllByRole('link').map((x) => x.textContent)).toEqual(['Users'])
  })

  it('does not say that it is your own access, or load you again, for another user', async () => {
    const user = userEvent.setup()
    const { state } = start({ left: ['users.read'] })
    await click(user, 'Remove role Support')
    expect(screen.queryByText('This is your own access.')).not.toBeInTheDocument()
    await click(user, 'Save')
    expect(await screen.findByText('None')).toBeInTheDocument()
    expect(state.mine).toEqual(['users.read'])
    expect(screen.queryByRole('heading', { name: 'No access' })).not.toBeInTheDocument()
  })

  it('shows the error of the api, e.g. for a deleted user', async () => {
    start()
    server.use(http.get('/api/v1/users/1/access', () => HttpResponse.json({ detail: "User with id '1' was not found" }, { status: 404 })))

    expect(await screen.findByRole('alert')).toHaveTextContent("User with id '1' was not found")
    expect(screen.getByRole('heading', { name: 'Access of User' })).toBeInTheDocument()
  })
})
