import { act, screen, waitFor, within } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import { http, HttpResponse } from 'msw'
import { beforeEach, describe, expect, it } from 'vitest'
import { getApi, getUrl, problemTypes } from '../api'
import { choiceLists, createdAndModified, getCountries, getPeople, person, personWithContactDetails, userItem, userWithPermission } from '../test/data'
import { go, renderPage } from '../test/renderPage'
import { server } from '../test/server'
import { answer, askApi, noContent, startSystem, status } from '../test/systemMode'
import App from './App'
import { pages } from './pages'

const entityType = { id: 'e1', key: 'user', name: 'User' }
const label = { ...createdAndModified('2026-01-01T10:00:00Z'), id: 'l1', name: 'System' }
const process = { ...createdAndModified('2026-01-01T10:00:00Z'), id: 'p1', name: 'Seed', status: 'NotStarted' }
const role = { ...createdAndModified('2026-01-01T10:00:00Z'), id: 'r1', isSystem: false, name: 'Support', permissions: ['people.read'] }
const access = { directPermissions: ['countries.read'], permissions: ['countries.read', 'people.read'], roles: [role], username: 'ada.lovelace' }
const withETag = { headers: { ETag: '"1"' } }
const me = { ...userWithPermission, id: '9', permissions: [...new Set(pages.flatMap((page) => page.permissions ?? [])), 'people.delete', 'users.delete', 'users.disable', 'users.manage-access'] }
const notSaved = 'Not saved: the site is read-only at the moment.'
const notSavedForm = `${notSaved} What you typed stays here, so you can save it later.`

let saved: unknown[] // the bodies of the changes that weren't refused, or the address of one without a body

const save = async ({ request }: { request: Request }) => {
  const body = await request.text()
  saved.push(body ? JSON.parse(body) : new URL(request.url).pathname)
  return answer({ ...person, id: '2' }, withETag)
}
const saveWithoutContent = async (info: { request: Request }) => {
  await save(info)
  return noContent()
}

beforeEach(async () => {
  saved = []
  await startSystem(
    http.get('/api/v1/me', () => answer(me)),
    http.get('/api/v1/me/access', () => answer(access)),
    http.get('/api/v1/me/person', () => answer(personWithContactDetails, withETag)),
    http.get('/api/v1/iso3166-countries', ({ request }) => answer(getCountries(request, 30))),
    http.get('/api/v1/entity-types', () => answer({ items: [entityType], startIndex: 0, totalCount: 1 })),
    http.get('/api/v1/entity-types/e1', () => answer(entityType)),
    http.get('/api/v1/labels', () => answer({ items: [label], startIndex: 0, totalCount: 1 })),
    http.get('/api/v1/labels/l1', () => answer(label)),
    http.get('/api/v1/processes', () => answer({ items: [process], startIndex: 0, totalCount: 1 })),
    http.get('/api/v1/processes/p1', () => answer(process)),
    http.get('/api/v1/people', ({ request }) => answer(getPeople(request, 1))),
    http.get('/api/v1/people/2', () => answer(personWithContactDetails, withETag)),
    http.get('/api/v1/users', () => answer({ items: [userItem], startIndex: 0, totalCount: 1 })),
    http.get('/api/v1/users/1', () => answer(userItem, withETag)),
    http.get('/api/v1/users/2', () => answer({ ...userItem, id: '2', isActive: false }, withETag)),
    http.get('/api/v1/users/1/access', () => answer(access, withETag)),
    http.get('/api/v1/roles', () => answer({ items: [{ ...role, id: 'r2', name: 'Editors' }], startIndex: 0, totalCount: 1 })),
    http.get('/api/v1/roles/r1', () => answer(role, withETag)),
    http.get('/api/v1/roles/r2', () => answer({ ...role, id: 'r2', name: 'Editors' }, withETag)),
    http.get('/api/v1/permissions', () => answer({ items: [{ description: 'x', key: 'users.read' }] })),
    http.post('/api/v1/users/1/access/changes', saveWithoutContent),
    http.put('/api/v1/roles/r1/permissions/:id', saveWithoutContent),
    http.delete('/api/v1/users/2/disabled', saveWithoutContent),
    http.delete('/api/v1/roles/r1', saveWithoutContent),
    http.put('/api/v1/me/preferences/appearance', saveWithoutContent),
    ...['/api/v1/people', '/api/v1/roles', '/api/v1/me'].map((path) => http.post(path, save)),
    ...['/api/v1/me/person', '/api/v1/people/2/contact-details'].map((path) => http.put(path, save)),
    ...choiceLists,
  )
})

const switchTo = async (mode: typeof status.mode) => {
  status.mode = mode
  await askApi()
}

// the names of all links and buttons of the page itself, without those of the menu and the path
function getControls() {
  const main = document.querySelector<HTMLElement>('.content')!
  const path = main.querySelector('.breadcrumb')
  return [...within(main).queryAllByRole('link'), ...within(main).queryAllByRole('button')].filter((x) => !path?.contains(x)).map((x) => x.getAttribute('aria-label') ?? x.textContent)
}

describe('while the system is read-only', () => {
  // everything that disappears; add a page here, otherwise the last test fails
  const hidden: Record<string, string[]> = {
    '/': [],
    '/countries': [],
    '/entity-types': [],
    '/entity-types/e1': [],
    '/labels': [],
    '/labels/l1': [],
    '/people': ['Add'],
    '/processes': [],
    '/processes/p1': [],
    '/people/2': ['Edit', 'Edit contact details', 'Delete person'],
    '/profile': ['Edit', 'Edit contact details'],
    '/profile/access': [],
    '/profile/preferences': [],
    '/roles': ['Add'],
    '/roles/r1': ['Edit', 'Delete role', 'Add permission', 'Remove permission people.read'],
    '/system': [],
    '/users': [],
    '/users/1': ['Edit', 'Disable', 'Delete user'],
    '/users/2': ['Edit', 'Enable', 'Delete user'], // who is disabled
    '/users/1/access': ['Add role', 'Remove role Support', 'Add permission', 'Remove direct permission countries.read'],
  }

  it.each(Object.entries(hidden))('has no button or link that can not work at %s, and has them again afterwards', async (address, expected) => {
    renderPage(<App />, address)
    await screen.findByRole('navigation', { name: 'Main' })
    await waitFor(() => expect(getControls()).toEqual(expect.arrayContaining(expected)))
    await waitFor(() => expect(screen.queryByText('Loading...')).not.toBeInTheDocument())
    const before = getControls()

    await switchTo('ReadOnly')

    expect(await screen.findByText('Read-only.')).toBeInTheDocument()
    const after = getControls()
    expect(before.filter((x) => !after.includes(x)).sort()).toEqual([...expected].sort())
    expect(after.filter((x) => !before.includes(x))).toEqual([])

    await switchTo('Normal')

    expect(getControls()).toEqual(before)
    expect(screen.queryByText('Read-only.')).not.toBeInTheDocument()
  })

  it('is tested for every page, except for the ones with a form, which stay as they are', () => {
    const tested = Object.keys(hidden)
    const missing = pages.map((page) => page.path).filter((path) => !/\/(new|edit)$/.test(path) && !tested.some((address) => new RegExp(`^${path.replace(/:\w+/g, '[^/]+')}$`).test(address)))
    expect(missing).toEqual([])
  })

  it('shows the message above the page, and the one of the next time', async () => {
    renderPage(<App />, '/countries')
    await screen.findByRole('cell', { name: 'Country 1' })
    status.message = 'Until 15:00 UTC.'

    await switchTo('ReadOnly')

    const banner = (await screen.findByText('Read-only.')).parentElement!
    await waitFor(() => expect(banner).toHaveTextContent('Read-only. You can look at everything, but not change anything at the moment. Until 15:00 UTC.'))
    expect(screen.getByRole('main').firstElementChild).toBe(banner)

    // the next time, without the previous message while the new one is loading
    await switchTo('Normal')
    let send = () => {}
    const waiting = new Promise<void>((resolve) => (send = resolve))
    server.use(
      http.get('/api/v1/system-status', async () => {
        await waiting
        return answer(status)
      }),
    )
    Object.assign(status, { message: 'Until 17:00 UTC.', mode: 'ReadOnly' })
    await act(async () => void (await getApi(getUrl('/v1/iso3166-countries'))))
    expect((await screen.findByText('Read-only.')).parentElement).toHaveTextContent(/at the moment\.$/)
    send()
    expect(await screen.findByText(/Until 17:00 UTC\./)).toBeInTheDocument()
  })

  it('does not show the message of another mode until the one of now is loaded', async () => {
    status.message = 'Everything works again.'
    renderPage(<App />, '/system') // which also has the status while the system is normal
    expect(await screen.findByRole('textbox', { name: 'Message' })).toHaveValue('Everything works again.')
    let send = () => {}
    const waiting = new Promise<void>((resolve) => (send = resolve))
    server.use(
      http.get('/api/v1/system-status', async () => {
        await waiting
        return answer(status)
      }),
    )
    Object.assign(status, { message: 'Until 15:00 UTC.', mode: 'ReadOnly' })
    await act(async () => void (await getApi(getUrl('/v1/iso3166-countries'))))

    const banner = (await screen.findByText('Read-only.')).parentElement!
    expect(banner).toHaveTextContent(/at the moment\.$/)
    send()
    await waitFor(() => expect(banner).toHaveTextContent(/at the moment\. Until 15:00 UTC\.$/))
  })

  it('does not need the message', async () => {
    server.use(http.get('/api/v1/system-status', () => answer({ title: 'Something is wrong' }, { status: 500 })))
    status.mode = 'ReadOnly'

    renderPage(<App />, '/countries')

    expect(await screen.findByText('Read-only.')).toBeInTheDocument()
    expect(await screen.findByRole('cell', { name: 'Country 1' })).toBeInTheDocument()
    expect(screen.queryByRole('alert')).not.toBeInTheDocument()
  })

  it.each([
    ['a new person', '/people/new', /^Display name/, 'Grace', { displayName: 'Grace' }],
    ['a new role', '/roles/new', /^Name/, 'Editors', { name: 'Editors' }],
    ['the own details', '/profile/edit', /^Given name/, 'Augusta', { givenName: 'Augusta' }],
    ['the contact details of a person', '/people/2/contact-details/edit', /^Email address 2/, 'x', { emailAddresses: [{ address: 'ada@example.com' }, { address: 'ada@home.examplex' }] }],
  ])('keeps an open form for %s with what was typed, which can be saved afterwards', async (_, address, label, text, expected) => {
    const user = userEvent.setup()
    renderPage(<App />, address)
    const field = await screen.findByLabelText<HTMLInputElement>(label)
    await user.type(field, text)
    const typed = field.value
    status.mode = 'ReadOnly'

    await user.click(screen.getByRole('button', { name: 'Save' }))

    expect((await screen.findByRole('alert')).textContent.trim()).toBe(notSavedForm)
    expect(screen.getByText('Read-only.')).toBeInTheDocument()
    expect(screen.getByLabelText(label)).toBe(field)
    expect(field).toHaveValue(typed)
    expect(field).toBeValid()
    expect(screen.getByRole('button', { name: 'Save' })).toHaveFocus()
    expect(saved).toEqual([])

    status.mode = 'Normal'
    await user.click(screen.getByRole('button', { name: 'Save' }))

    await waitFor(() => expect(saved).toMatchObject([expected]))
    expect(screen.queryByText('Read-only.')).not.toBeInTheDocument()
  })

  it.each([
    ['/roles/r1', 'Add permission', 'Permission', 'users.read', '/api/v1/roles/r1/permissions/users.read'],
  ])('keeps the open form at %s to "%s" with what was chosen, until it is closed', async (address, button, label, text, path) => {
    const user = userEvent.setup()
    renderPage(<App />, address)
    await user.click(await screen.findByRole('button', { name: button }))
    await user.type(screen.getByRole('combobox', { name: label }), text)
    await screen.findByRole('option', { name: new RegExp(text) })
    await user.keyboard('{Enter}')
    const chosen = screen.getByRole<HTMLInputElement>('combobox', { name: label }).value
    expect(chosen).toContain(text)
    status.mode = 'ReadOnly'

    await user.click(screen.getByRole('button', { name: 'Add' }))

    expect((await screen.findByRole('alert')).textContent.trim()).toBe(notSaved)
    expect(screen.queryByRole('button', { name: button })).not.toBeInTheDocument()
    expect(screen.queryByRole('button', { name: /^Remove/ })).not.toBeInTheDocument()
    expect(screen.getByRole('combobox', { name: label })).toHaveValue(chosen)

    status.mode = 'Normal'
    await user.click(screen.getByRole('button', { name: 'Add' }))
    expect(await screen.findByText(/ added$/)).toBeInTheDocument()
    expect(saved).toEqual([path])

    await switchTo('ReadOnly')
    await user.click(screen.getByRole('button', { name: 'Close' }))
    expect(screen.queryByRole('combobox', { name: label })).not.toBeInTheDocument()
    expect(screen.getByRole('heading', { level: 1 })).toHaveFocus() // the button that opened it is gone
  })

  it.each([
    ['/users/1/access', 'Add permission', 'Permission', 'users.read', 'direct permission', { addPermissions: ['users.read'], addRoleIds: [], removePermissions: ['countries.read'], removeRoleIds: [] }],
    ['/users/1/access', 'Add role', 'Role', 'Editors', 'role', { addPermissions: [], addRoleIds: ['r2'], removePermissions: ['countries.read'], removeRoleIds: [] }],
  ])('keeps what is marked at %s with "%s", which can only be undone then, and saved afterwards', async (address, button, label, text, name, expected) => {
    const user = userEvent.setup()
    renderPage(<App />, address)
    await user.click(await screen.findByRole('button', { name: 'Remove direct permission countries.read' }))
    await user.click(screen.getByRole('button', { name: button }))
    await user.type(screen.getByRole('combobox', { name: label }), text)
    await screen.findByRole('option', { name: new RegExp(text) })
    await user.keyboard('{Enter}')
    const undo = await screen.findByRole('button', { name: `Undo ${name} ${text}` })
    status.mode = 'ReadOnly'

    await user.click(screen.getByRole('button', { name: 'Save' }))

    expect((await screen.findByRole('alert')).textContent.trim()).toBe(`${notSaved} Your changes stay here, so you can save them later.`)
    expect(screen.getByRole('button', { name: 'Save' })).toHaveFocus()
    expect(screen.queryByRole('button', { name: button })).not.toBeInTheDocument()
    expect(screen.queryByRole('combobox', { name: label })).not.toBeInTheDocument()
    expect(screen.queryByRole('button', { name: /^Remove/ })).not.toBeInTheDocument()
    expect(undo).toBeEnabled()
    expect(saved).toEqual([])

    status.mode = 'Normal'
    await user.click(screen.getByRole('button', { name: 'Save' }))
    await waitFor(() => expect(saved).toEqual([expected]))
    await waitFor(() => expect(undo).not.toBeInTheDocument())
  })

  it('says that nothing was deleted, and moves the focus to the heading when the question is cancelled', async () => {
    const user = userEvent.setup()
    renderPage(<App />, '/roles/r1')
    await user.click(await screen.findByRole('button', { name: 'Delete role' }))
    status.mode = 'ReadOnly'

    await user.click(screen.getByRole('button', { name: 'Delete' }))

    expect((await screen.findByRole('alert')).textContent.trim()).toBe(notSaved)
    expect(saved).toEqual([])
    await user.click(screen.getByRole('button', { name: 'Cancel' }))
    expect(screen.queryByRole('button', { name: 'Delete role' })).not.toBeInTheDocument()
    expect(screen.getByRole('heading', { level: 1 })).toHaveFocus()
  })

  it('says that a user was not enabled, and moves the focus to the heading because the button is gone', async () => {
    const user = userEvent.setup()
    renderPage(<App />, '/users/2')
    await screen.findByRole('button', { name: 'Enable' })
    status.mode = 'ReadOnly'

    await user.click(screen.getByRole('button', { name: 'Enable' }))

    expect((await screen.findByRole('alert')).textContent.trim()).toBe(notSaved)
    expect(screen.queryByRole('button', { name: 'Enable' })).not.toBeInTheDocument()
    expect(screen.getByRole('heading', { level: 1 })).toHaveFocus()
  })

  it('still saves preferences', async () => {
    const user = userEvent.setup()
    status.mode = 'ReadOnly'
    renderPage(<App />, '/profile/preferences')

    await user.selectOptions(await screen.findByRole('combobox', { name: 'Theme' }), 'Dark')

    await waitFor(() => expect(saved).toEqual([{ mainColor: 'Blue', theme: 'Dark' }]))
    expect(screen.queryByRole('alert')).not.toBeInTheDocument()
  })

  it('tells someone new that they can not register, until they can', async () => {
    const user = userEvent.setup()
    let isRegistered = false
    server.use(
      http.get('/api/v1/me', () => (isRegistered ? answer(me) : answer({ type: problemTypes.userNotRegistered }, { status: 403 }))),
      http.post('/api/v1/me', async (info) => {
        if (status.mode === 'ReadOnly') return undefined
        isRegistered = true
        return save(info)
      }),
    )
    status.mode = 'ReadOnly'
    renderPage(<App />)

    expect(await screen.findByText("You can't register at the moment, because nothing can be changed on this site. Please come back later.")).toBeInTheDocument()
    expect(screen.queryByRole('textbox')).not.toBeInTheDocument()
    expect(screen.queryByText('Read-only.')).not.toBeInTheDocument()
    await user.click(screen.getByRole('button', { name: 'Try again' }))
    await askApi()
    expect(screen.queryByRole('textbox')).not.toBeInTheDocument()

    status.mode = 'Normal'
    await user.click(screen.getByRole('button', { name: 'Try again' }))
    await user.type(await screen.findByRole('textbox', { name: 'Username' }), 'ada.l')
    status.mode = 'ReadOnly' // the form stays from now on, also when it is empty for a moment
    await user.click(screen.getByRole('button', { name: 'Register' }))
    expect((await screen.findByRole('alert')).textContent.trim()).toBe(notSavedForm)
    await user.clear(screen.getByRole('textbox', { name: 'Username' }))
    await user.type(screen.getByRole('textbox', { name: 'Username' }), 'ada.lovelace')

    status.mode = 'Normal'
    await user.click(screen.getByRole('button', { name: 'Register' }))
    expect(await screen.findByRole('heading', { name: 'Hello ada.lovelace' })).toBeInTheDocument()
    expect(saved).toMatchObject([{ username: 'ada.lovelace' }])
  })

  it('says nothing about the mode to someone who is not signed in', async () => {
    await switchTo('ReadOnly')
    server.use(http.get('/api/v1/me', () => HttpResponse.json({}, { status: 401 })))

    renderPage(<App />, '/countries')

    expect(await screen.findByRole('link', { name: 'Sign in' })).toBeInTheDocument()
    expect(screen.queryByText('Read-only.')).not.toBeInTheDocument()
  })
})

describe('while the system is down', () => {
  const heading = 'Down for maintenance'
  const stillThere = "What you didn't save yet is still there when the site works again, as long as you keep this page open."
  const tryAgain = () => screen.getByRole('button', { name: 'Try again' }) // the one of the page that was open is hidden

  it('keeps an open form behind the page for down, also after "Try again" while it is still down', async () => {
    const user = userEvent.setup()
    renderPage(<App />, '/people/new')
    const field = await screen.findByLabelText(/^Display name/)
    await user.type(field, 'Grace')
    Object.assign(status, { message: 'Until 15:00 UTC.', mode: 'Down' })

    await user.click(screen.getByRole('button', { name: 'Save' }))

    expect(await screen.findByRole('heading', { name: heading, level: 1 })).toHaveFocus()
    expect(document.title).toBe(`${heading} - Desic`)
    expect(screen.getByText('Until 15:00 UTC.')).toBeInTheDocument()
    expect(screen.getByText(stillThere)).toBeInTheDocument()
    expect(field).not.toBeVisible()
    expect(screen.queryByRole('navigation')).not.toBeInTheDocument()

    status.message = 'Until 17:00 UTC.'
    await user.click(tryAgain())
    expect(await screen.findByText('Until 17:00 UTC.')).toBeInTheDocument()
    await user.dblClick(tryAgain())
    await askApi()
    expect(field).not.toBeVisible()

    status.mode = 'Normal'
    await user.dblClick(tryAgain())

    await waitFor(() => expect(field).toBeVisible())
    expect(screen.getByLabelText(/^Display name/)).toBe(field) // the same one, not a new form
    expect(field).toHaveValue('Grace')
    expect(screen.queryByText(heading)).not.toBeInTheDocument()
    expect(screen.getByRole('heading', { name: 'Add person', level: 1 })).toHaveFocus()
    expect(document.title).toBe('Add person - Desic')
    expect(screen.getByRole('alert').textContent.trim()).toBe('Not saved: the site was down for maintenance. What you typed is still here.')
    expect(saved).toEqual([])

    await user.click(screen.getByRole('button', { name: 'Save' }))
    await waitFor(() => expect(saved).toMatchObject([{ displayName: 'Grace' }]))
  })

  it('keeps the form to add a permission, first read-only and then down, and says what happened', async () => {
    const user = userEvent.setup()
    renderPage(<App />, '/roles/r1')
    await user.click(await screen.findByRole('button', { name: 'Add permission' }))
    await user.type(screen.getByRole('combobox', { name: 'Permission' }), 'users.read')
    await screen.findByRole('option', { name: /users.read/ })
    await user.keyboard('{Enter}')
    const field = screen.getByRole<HTMLInputElement>('combobox', { name: 'Permission' })
    const chosen = field.value
    await switchTo('ReadOnly')
    status.mode = 'Down'

    await user.click(screen.getByRole('button', { name: 'Add' }))
    await screen.findByText(heading)
    status.mode = 'Normal'
    await user.click(tryAgain())

    expect((await screen.findByRole('alert')).textContent.trim()).toBe('The site was down for maintenance.')
    expect(screen.getByRole('combobox', { name: 'Permission' })).toBe(field)
    expect(field).toHaveValue(chosen)
  })

  it('keeps what is marked while it is down, without a question when going back, and says what happened', async () => {
    const user = userEvent.setup()
    renderPage(<App />, '/users/1')
    await user.click(await screen.findByRole('link', { name: 'Access' }))
    await user.click(await screen.findByRole('button', { name: 'Remove role Support' }))
    status.mode = 'Down'
    await user.click(screen.getByRole('button', { name: 'Save' }))
    await screen.findByText(heading)
    expect(screen.getByText(stillThere)).toBeInTheDocument()

    await go('back')
    status.mode = 'Normal'
    await user.click(tryAgain())

    expect((await screen.findByRole('alert')).textContent.trim()).toBe('Not saved: the site was down for maintenance. Your changes are still here.')
    expect(screen.queryByText(/^You have changes/)).not.toBeInTheDocument()
    expect(screen.getByRole('button', { name: 'Undo role Support' })).toBeInTheDocument()
    await user.click(screen.getByRole('button', { name: 'Save' }))
    await waitFor(() => expect(saved).toEqual([{ addPermissions: [], addRoleIds: [], removePermissions: [], removeRoleIds: ['r1'] }]))
  })

  it('keeps a form that was opened while the user was still loaded again, which is then refused', async () => {
    const user = userEvent.setup()
    let send = () => {}
    const waiting = new Promise<void>((resolve) => (send = resolve))
    renderPage(<App />, '/roles/r1')
    await user.click(await screen.findByRole('button', { name: 'Add permission' }))
    await user.type(screen.getByRole('combobox', { name: 'Permission' }), 'users.read')
    await screen.findByRole('option', { name: /users.read/ })
    await user.keyboard('{Enter}')
    server.use(
      http.get('/api/v1/me', async () => {
        await waiting
        return undefined // so refused by then
      }),
    )
    await user.click(screen.getByRole('button', { name: 'Add' })) // the user can have this role, so it loads the user again
    await waitFor(() => expect(saved).toHaveLength(1))
    await user.click(screen.getByRole('link', { name: 'People' }))
    await user.click(await screen.findByRole('link', { name: 'Add' }))
    const field = await screen.findByLabelText(/^Display name/)
    await user.type(field, 'Grace')

    status.mode = 'Down'
    send()
    await screen.findByText(heading)
    expect(screen.getByText(stillThere)).toBeInTheDocument()
    status.mode = 'Normal'
    await user.click(tryAgain())

    await waitFor(() => expect(field).toBeVisible())
    expect(field).toHaveValue('Grace')
  })

  it('shows the message of now, and not the one of an earlier time, while the status is loading', async () => {
    renderPage(<App />, '/countries')
    await screen.findByRole('cell', { name: 'Country 1' })
    status.message = 'Until 15:00 UTC.'
    await switchTo('Down')
    expect(await screen.findByText('Until 15:00 UTC.')).toBeInTheDocument()
    await switchTo('Normal')
    server.use(http.get('/api/v1/system-status', () => new Promise<undefined>(() => {}))) // e.g. without the database
    Object.assign(status, { message: 'Until 17:00 UTC.', mode: 'Down' })

    await act(async () => void (await getApi(getUrl('/v1/me')).catch(() => {})))

    expect(await screen.findByText('Until 17:00 UTC.')).toBeInTheDocument()
  })

  it('has no links, so that nothing opens another page behind it', async () => {
    const user = userEvent.setup()
    renderPage(<App />, '/roles/new')
    await user.type(await screen.findByLabelText(/^Name/), 'Editors')

    await switchTo('Down')

    expect(screen.queryAllByRole('link')).toEqual([])
    expect(screen.getByRole('button', { name: 'Sign out' })).toBeInTheDocument()
    await user.click(screen.getByText('Desic'))
    await switchTo('Normal')
    expect(screen.getByLabelText(/^Name/)).toHaveValue('Editors')
    expect(screen.getByRole('link', { name: 'Desic' })).toHaveAttribute('href', '/')
    expect(screen.getByRole('link', { name: 'Profile' })).toBeInTheDocument()
  })

  it('shows a tab that is opened then its page afterwards, with the title and the focus', async () => {
    const user = userEvent.setup()
    status.mode = 'Down'
    renderPage(<App />, '/countries')

    expect(await screen.findByRole('heading', { name: heading })).toHaveFocus()
    expect(await screen.findByText("This site can't be used at the moment. Please come back later.")).toBeInTheDocument()
    expect(screen.queryByText(stillThere)).not.toBeInTheDocument()

    status.mode = 'Normal'
    await user.click(tryAgain())

    expect(await screen.findByRole('cell', { name: 'Country 1' })).toBeInTheDocument()
    expect(screen.getByRole('heading', { name: 'Countries' })).toHaveFocus()
    expect(document.title).toBe('Countries - Desic')
  })

  it('leaves the focus where the user put it in the meantime', async () => {
    renderPage(<App />, '/countries')
    await screen.findByRole('cell', { name: 'Country 1' })
    await switchTo('Down')
    screen.getByRole('button', { name: 'Sign out' }).focus()

    await switchTo('Normal')

    expect(screen.getByRole('button', { name: 'Sign out' })).toHaveFocus()
  })

  it('loads the next page of a list that was refused by itself afterwards', async () => {
    const user = userEvent.setup()
    renderPage(<App />, '/countries')
    await screen.findByRole('cell', { name: 'Country 1' })
    status.mode = 'Down'
    await user.click(screen.getByRole('button', { name: 'Next' }))
    await screen.findByText(heading)

    status.mode = 'Normal'
    await user.click(tryAgain())

    expect(await screen.findByRole('cell', { name: 'Country 11' })).toBeInTheDocument()
    expect(screen.queryByRole('alert')).not.toBeInTheDocument()
  })

  it('shows the message of the refusal without the database, and still knows when it works again', async () => {
    const user = userEvent.setup()
    let hasDatabase = false
    server.use(http.get('/api/v1/system-status', () => (hasDatabase ? undefined : answer({ title: 'Something is wrong' }, { status: 500 }))))
    renderPage(<App />, '/people/new')
    await user.type(await screen.findByLabelText(/^Display name/), 'Grace')
    Object.assign(status, { message: 'Of the configuration', mode: 'Down' })

    await user.click(screen.getByRole('button', { name: 'Save' }))

    expect(await screen.findByText('Of the configuration')).toBeInTheDocument()
    expect(screen.queryByRole('button', { name: 'Change the mode' })).not.toBeInTheDocument()
    await user.click(tryAgain())
    await act(() => new Promise((resolve) => setTimeout(resolve, 50)))
    expect(screen.getByText('Of the configuration')).toBeInTheDocument()

    hasDatabase = true
    status.mode = 'Normal'
    await user.click(tryAgain())
    await waitFor(() => expect(screen.getByLabelText(/^Display name/)).toBeVisible())
    expect(screen.getByLabelText(/^Display name/)).toHaveValue('Grace')
  })

  it('shows the message to someone who is not registered, who can register afterwards', async () => {
    const user = userEvent.setup()
    const refuseNew = () => answer({ status: 403, title: 'Not registered', type: problemTypes.userNotRegistered }, { status: 403 })
    server.use(
      http.get('/api/v1/system-status', refuseNew),
      http.get('/api/v1/me', () => (status.mode === 'Down' ? undefined : refuseNew())),
    )
    Object.assign(status, { message: 'Until 15:00 UTC.', mode: 'Down' })
    renderPage(<App />)

    expect(await screen.findByText('Until 15:00 UTC.')).toBeInTheDocument()
    expect(screen.queryByText(stillThere)).not.toBeInTheDocument()
    status.mode = 'Normal'
    await user.click(tryAgain())
    const field = await screen.findByRole('textbox', { name: 'Username' })
    await user.type(field, 'ada.lovelace')

    // down again, now with a form that is open
    status.mode = 'Down'
    await user.click(screen.getByRole('button', { name: 'Register' }))
    expect(await screen.findByText(stillThere)).toBeInTheDocument()
    status.mode = 'Normal'
    await user.click(tryAgain())

    await waitFor(() => expect(field).toBeVisible())
    expect(field).toHaveValue('ada.lovelace')
    expect(screen.getByRole('alert')).toHaveTextContent('Not saved: the site was down for maintenance. What you typed is still here.')
  })

  it('shows the form again when the session ended in the meantime, which says so when it is saved', async () => {
    const user = userEvent.setup()
    renderPage(<App />, '/people/new')
    await user.type(await screen.findByLabelText(/^Display name/), 'Grace')
    await switchTo('Down')
    server.use(http.all('/api/*', () => HttpResponse.json({}, { status: 401 })))

    await user.click(tryAgain())

    await waitFor(() => expect(screen.getByLabelText(/^Display name/)).toBeVisible())
    expect(screen.getByLabelText(/^Display name/)).toHaveValue('Grace')
    await user.click(screen.getByRole('button', { name: 'Save' }))
    expect(await screen.findByRole('link', { name: 'Sign in again' })).toBeInTheDocument()
  })

  it('lets someone whose session ended sign in, in a tab that was opened while it was down', async () => {
    const user = userEvent.setup()
    status.mode = 'Down'
    renderPage(<App />, '/countries')
    await screen.findByText(heading)
    server.use(http.all('/api/*', () => HttpResponse.json({}, { status: 401 })))

    await user.click(tryAgain())

    expect(await screen.findByRole('link', { name: 'Sign in' })).toBeInTheDocument()
  })

  it('only lets who may change the mode do that, also in a new tab', async () => {
    status.canChange = false
    status.mode = 'Down'
    const { unmount } = renderPage(<App />, '/countries')
    await screen.findByText(heading)
    await askApi()
    expect(screen.queryByRole('button', { name: 'Change the mode' })).not.toBeInTheDocument()
    unmount()

    const user = userEvent.setup()
    status.canChange = true
    renderPage(<App />, '/countries')
    await user.click(await screen.findByRole('button', { name: 'Change the mode' }))
    expect(screen.getByRole('combobox', { name: 'Mode' })).toHaveFocus()
    await user.click(screen.getByRole('button', { name: 'Cancel' }))
    expect(screen.getByRole('button', { name: 'Change the mode' })).toHaveFocus()

    // another message, while it stays down
    await user.click(screen.getByRole('button', { name: 'Change the mode' }))
    await user.type(screen.getByRole('textbox', { name: 'Message' }), 'Until 17:00 UTC.')
    await user.click(screen.getByRole('button', { name: 'Save' }))
    expect(await screen.findByText('Until 17:00 UTC.')).toBeInTheDocument()
    expect(screen.getByRole('heading', { name: heading })).toHaveFocus()
    expect(screen.queryByRole('combobox', { name: 'Mode' })).not.toBeInTheDocument()

    await user.click(screen.getByRole('button', { name: 'Change the mode' }))
    await user.selectOptions(screen.getByRole('combobox', { name: 'Mode' }), 'Normal')
    await user.click(screen.getByRole('button', { name: 'Save' }))
    expect(await screen.findByRole('cell', { name: 'Country 1' })).toBeInTheDocument()
    expect(status).toMatchObject({ message: 'Until 17:00 UTC.', mode: 'Normal' })
    expect(screen.getByRole('heading', { name: 'Countries' })).toHaveFocus()
  })

  it('starts the page "System" that was open behind it anew, with the mode of now', async () => {
    const user = userEvent.setup()
    renderPage(<App />, '/system')
    await user.selectOptions(await screen.findByRole('combobox', { name: 'Mode' }), 'Down')
    await user.click(screen.getByRole('button', { name: 'Save' }))
    await user.click(screen.getByRole('button', { name: 'Take down' }))
    expect(await screen.findByRole('heading', { name: heading })).toHaveFocus()

    await user.click(await screen.findByRole('button', { name: 'Change the mode' }))
    const ids = [...document.querySelectorAll('[id]')].map((x) => x.id)
    expect(ids).toEqual([...new Set(ids)]) // the same form is also on the page behind it
    await user.selectOptions(screen.getByRole('combobox', { name: 'Mode' }), 'ReadOnly')
    await user.click(screen.getByRole('button', { name: 'Save' }))

    expect(await screen.findByRole('heading', { name: 'System' })).toHaveFocus()
    await waitFor(() => expect(screen.getByRole('combobox', { name: 'Mode' })).toHaveValue('ReadOnly'))
    await user.type(screen.getByRole('textbox', { name: 'Message' }), 'Until 15:00 UTC.')
    await user.click(screen.getByRole('button', { name: 'Save' }))
    expect(await screen.findByText(/at the moment\. Until 15:00 UTC\.$/)).toBeInTheDocument()
    expect(status).toMatchObject({ message: 'Until 15:00 UTC.', mode: 'ReadOnly' })
  })

  it('does not lose a preference that could not be saved', async () => {
    const user = userEvent.setup()
    renderPage(<App />, '/profile/preferences')
    await screen.findByRole('combobox', { name: 'Theme' })
    status.mode = 'Down'
    await user.selectOptions(screen.getByRole('combobox', { name: 'Theme' }), 'Dark')
    await screen.findByText(heading)
    status.mode = 'Normal'
    await user.click(tryAgain())

    expect(await screen.findByText(/^Your preferences are not saved\. The site was down for maintenance\./)).toBeInTheDocument()
    await user.click(tryAgain())
    await waitFor(() => expect(saved).toEqual([{ mainColor: 'Blue', theme: 'Dark' }]))
  })
})

describe('when the answers do not agree about the mode', () => {
  it('ignores the mode of an answer to an older request', async () => {
    renderPage(<App />, '/countries')
    await screen.findByRole('cell', { name: 'Country 1' })
    let send = () => {}
    const waiting = new Promise<void>((resolve) => (send = resolve))
    server.use(
      http.get('/api/v1/people', async () => {
        await waiting
        return HttpResponse.json({ items: [], startIndex: 0 }, { headers: { 'System-Mode': 'ReadOnly' } })
      }),
    )
    const older = getApi(getUrl('/v1/people'))

    await askApi()
    send()
    await older

    expect(screen.queryByText('Read-only.')).not.toBeInTheDocument()
    await switchTo('ReadOnly')
    expect(await screen.findByText('Read-only.')).toBeInTheDocument()
  })

  // e.g. while the instances of the api restart with another setting
  it.each([
    ['/countries', 'ReadOnly'],
    ['/countries', 'Down'],
    ['/system', 'ReadOnly'],
    ['/system', 'Down'],
  ] as const)('stops asking at %s when some of them say %s', async (address, other) => {
    let count = 0
    const change = () => (status.mode = count++ % 2 ? 'Normal' : other)
    server.use(
      http.get('/api/v1/iso3166-countries', ({ request }) => {
        change()
        return status.mode === 'Down' ? undefined : answer(getCountries(request, 3))
      }),
      http.get('/api/v1/system-status', () => {
        change()
        return answer(status)
      }),
    )

    renderPage(<App />, address)

    await new Promise((resolve) => setTimeout(resolve, 300))
    const settled = count
    await new Promise((resolve) => setTimeout(resolve, 300))
    expect(count).toBe(settled)
    expect(count).toBeGreaterThan(0)
    expect(count).toBeLessThan(8)
  })

  it('takes the mode from the status itself when its answer has no header, without asking again', async () => {
    let count = 0
    server.use(
      http.get('/api/v1/system-status', () => {
        count++
        return HttpResponse.json({ ...status, mode: 'ReadOnly' })
      }),
    )

    renderPage(<App />, '/system')

    expect(await screen.findByText('Read-only.')).toBeInTheDocument()
    await act(() => new Promise((resolve) => setTimeout(resolve, 300)))
    expect(count).toBe(1)
  })

  // something between the site and the api can remove the header
  it('comes back with what was typed when no answer has the header, also for who changes the mode', async () => {
    const user = userEvent.setup()
    server.use(
      http.get('/api/v1/me', () => (status.mode === 'Down' ? undefined : HttpResponse.json(me))),
      http.get('/api/v1/system-status', () => HttpResponse.json(status)),
      http.put('/api/v1/system-status', async ({ request }) => HttpResponse.json(Object.assign(status, await request.json()))),
      http.post('/api/v1/people', () => HttpResponse.json({ status: 503, title: 'Down', type: problemTypes.down }, { status: 503 })),
    )
    renderPage(<App />, '/people/new')
    const field = await screen.findByLabelText(/^Display name/)
    await user.type(field, 'Grace')
    status.mode = 'Down'
    await user.click(screen.getByRole('button', { name: 'Save' }))
    await screen.findByText('Down for maintenance')

    status.mode = 'Normal'
    await user.click(screen.getByRole('button', { name: 'Try again' }))
    await waitFor(() => expect(field).toBeVisible())

    status.mode = 'Down'
    await user.click(screen.getByRole('button', { name: 'Save' }))
    await user.click(await screen.findByRole('button', { name: 'Change the mode' }))
    await user.selectOptions(screen.getByRole('combobox', { name: 'Mode' }), 'Normal')
    await user.click(within(screen.getByRole('form', { name: 'Change the mode' })).getByRole('button', { name: 'Save' }))
    await waitFor(() => expect(field).toBeVisible())
    expect(field).toHaveValue('Grace')
  })

  it('does not keep asking when a refusal because it is down has no header', async () => {
    let count = 0
    const refusal = { status: 503, title: 'Down', type: problemTypes.down }
    server.use(
      http.get('/api/v1/me', () => HttpResponse.json(me)),
      http.get('/api/v1/system-status', () => {
        count++
        return HttpResponse.json({ ...status, mode: 'Down' })
      }),
      http.get('/api/v1/iso3166-countries', () => {
        count++
        return HttpResponse.json(refusal, { status: 503 })
      }),
    )

    renderPage(<App />, '/countries')

    expect(await screen.findByRole('heading', { name: 'Down for maintenance' })).toBeInTheDocument()
    await act(() => new Promise((resolve) => setTimeout(resolve, 300)))
    expect(count).toBe(2)
  })

  it('loads a list by itself whose refusal arrives after a newer answer, but only once until something is loaded', async () => {
    const user = userEvent.setup()
    let count = 0
    let send = () => {}
    const refuse = () => HttpResponse.json({ status: 503, title: 'Down', type: problemTypes.down }, { headers: { 'System-Mode': 'Down' }, status: 503 })
    const refuseLate = async () => {
      count++
      await new Promise<void>((resolve) => (send = resolve))
      return refuse()
    }
    server.use(http.get('/api/v1/iso3166-countries', refuseLate))
    renderPage(<App />, '/countries')
    await waitFor(() => expect(count).toBe(1))
    await askApi() // it already works again
    send()
    await waitFor(() => expect(count).toBe(2))
    await askApi()
    send()

    expect((await screen.findByText(/^The site was down for maintenance\./)).closest('[role=alert]')).toBeVisible()
    await act(() => new Promise((resolve) => setTimeout(resolve, 100)))
    expect(count).toBe(2)
    expect(screen.queryByText('Down for maintenance')).not.toBeInTheDocument()

    server.use(http.get('/api/v1/iso3166-countries', ({ request }) => (status.mode === 'Down' ? refuse() : answer(getCountries(request, 30)))))
    await user.click(screen.getByRole('button', { name: 'Try again' }))
    expect(await screen.findByRole('cell', { name: 'Country 1' })).toBeInTheDocument()

    // so the next time it does it again
    status.mode = 'Down'
    await user.click(screen.getByRole('button', { name: 'Next' }))
    await screen.findByText('Down for maintenance')
    await switchTo('Normal')
    expect(await screen.findByRole('cell', { name: 'Country 11' })).toBeInTheDocument()
  })

  it('offers "Try again" when the user is refused again', async () => {
    const user = userEvent.setup()
    let count = 0
    server.use(
      http.get('/api/v1/me', () => {
        if (++count > 2) return undefined
        return HttpResponse.json({ status: 503, title: 'Down', type: problemTypes.down }, { headers: { 'System-Mode': 'Down' }, status: 503 })
      }),
    )
    renderPage(<App />, '/countries')

    expect((await screen.findByText(/^The site was down for maintenance\./)).closest('[role=alert]')).toBeVisible() // by now the status says that it works
    await act(() => new Promise((resolve) => setTimeout(resolve, 100)))
    expect(count).toBe(2)
    await user.click(await screen.findByRole('button', { name: 'Try again' }))
    expect(await screen.findByRole('cell', { name: 'Country 1' })).toBeInTheDocument()
  })
})
