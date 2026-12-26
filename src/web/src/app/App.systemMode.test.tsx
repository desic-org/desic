import { act, screen, waitFor, within } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import { http, HttpResponse } from 'msw'
import { beforeEach, describe, expect, it } from 'vitest'
import { getApi, getUrl, problemTypes } from '../api'
import { choiceLists, createdAndModified, getCountries, getPeople, person, personWithContactDetails, userItem, userWithPermission } from '../test/data'
import { renderPage } from '../test/renderPage'
import { server } from '../test/server'
import { answer, askApi, noContent, startSystem, status } from '../test/systemMode'
import App from './App'
import { pages } from './pages'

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
    http.get('/api/v1/people', ({ request }) => answer(getPeople(request, 1))),
    http.get('/api/v1/people/2', () => answer(personWithContactDetails, withETag)),
    http.get('/api/v1/users', () => answer({ items: [userItem], startIndex: 0, totalCount: 1 })),
    http.get('/api/v1/users/1', () => answer(userItem, withETag)),
    http.get('/api/v1/users/2', () => answer({ ...userItem, id: '2', isActive: false }, withETag)),
    http.get('/api/v1/users/1/access', () => answer(access)),
    http.get('/api/v1/roles', () => answer({ items: [{ ...role, id: 'r2', name: 'Editors' }], startIndex: 0, totalCount: 1 })),
    http.get('/api/v1/roles/r1', () => answer(role, withETag)),
    http.get('/api/v1/permissions', () => answer({ items: [{ description: 'x', key: 'users.read' }] })),
    http.put('/api/v1/users/1/:kind/:id', saveWithoutContent),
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
    '/people': ['Add'],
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
    ['/users/1/access', 'Add permission', 'Permission', 'users.read', '/api/v1/users/1/permissions/users.read'],
    ['/users/1/access', 'Add role', 'Role', 'Editors', '/api/v1/users/1/roles/r2'],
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
  it.each(['/countries', '/system'])('stops asking for the status at %s', async (address) => {
    let count = 0
    const change = () => (status.mode = count++ % 2 ? 'Normal' : 'ReadOnly')
    server.use(
      http.get('/api/v1/iso3166-countries', ({ request }) => {
        change()
        return answer(getCountries(request, 3))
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
    expect(count).toBeLessThan(6)
  })

  it('asks for the status only once more when its answers have no header', async () => {
    let count = 0
    server.use(
      http.get('/api/v1/system-status', () => {
        count++
        return HttpResponse.json({ ...status, mode: 'ReadOnly' })
      }),
    )

    renderPage(<App />, '/system')

    await new Promise((resolve) => setTimeout(resolve, 300))
    expect(count).toBe(2)
  })
})
