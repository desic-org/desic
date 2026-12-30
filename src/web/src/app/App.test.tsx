import { act, screen, within } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import { http, HttpResponse, type PathParams } from 'msw'
import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest'
import { problemTypes } from '../api'
import { choiceLists, createdAndModified, deleted, getCountries, getPeople, person, personWithContactDetails, userItem, userWithPermission } from '../test/data'
import { go, renderPage } from '../test/renderPage'
import { server } from '../test/server'
import App from './App'

beforeEach(() => server.use(...choiceLists)) // for the form of a person

const myPerson = http.get('/api/v1/me/person', () => HttpResponse.json(person, { headers: { ETag: '"1"' } }))
const notRegistered = () => HttpResponse.json({ type: problemTypes.userNotRegistered }, { status: 403 })
const all = ['countries.read', 'people.read', 'users.read', 'roles.read']

function signedInAs(permissions: string[]) {
  server.use(http.get('/api/v1/me', () => HttpResponse.json({ ...userWithPermission, permissions })), myPerson)
}

// the paths of the requests that nothing else in the test answers; call it first, later handlers take precedence
function recordRequests() {
  const paths: string[] = []
  server.use(
    http.all('/api/*', ({ request }) => {
      paths.push(new URL(request.url).pathname)
      return HttpResponse.json({}, { status: 500 })
    }),
  )
  return paths
}

function menuItems() {
  const menu = screen.queryByRole('navigation', { name: 'Main' })
  return menu ? within(menu).getAllByRole('link').map((link) => link.textContent) : []
}

// the link in the path above the heading; the menu can have one with the same name
function pathLink(name: string) {
  return within(screen.getByRole('navigation', { name: 'Breadcrumb' })).getByRole('link', { name })
}

describe('App', () => {
  afterEach(() => {
    vi.restoreAllMocks()
  })

  it('lets someone who is not signed in sign in', async () => {
    server.use(http.get('/api/v1/me', () => HttpResponse.json({}, { status: 401 })))

    renderPage(<App />)

    expect(await screen.findByRole('link', { name: 'Sign in' })).toHaveAttribute('href', '/bff/login')
    expect(screen.queryByRole('button', { name: 'Sign out' })).not.toBeInTheDocument()
    expect(screen.queryByRole('alert')).not.toBeInTheDocument()
  })

  it('shows that signing in failed', async () => {
    server.use(http.get('/api/v1/me', () => HttpResponse.json({}, { status: 401 })))

    renderPage(<App />, '/?signin=failed')

    expect(await screen.findByRole('alert')).toHaveTextContent('Signing in did not work')
  })

  // the bff validates returnUrl; the expected links are written out, not built with the code under test
  it.each([
    ['/', '/bff/login'],
    ['/?signin=failed', '/bff/login'],
    ['/?x=1', '/bff/login?returnUrl=%2F%3Fx%3D1'],
    ['/countries', '/bff/login?returnUrl=%2Fcountries'],
    ['/countries?signin=failed', '/bff/login?returnUrl=%2Fcountries'],
    ['/countries?x=1&signin=failed&y=2', '/bff/login?returnUrl=%2Fcountries%3Fx%3D1%26y%3D2'],
    ['/people?nameContains=R%26D%3D1%25+x%2By%C3%A9', '/bff/login?returnUrl=%2Fpeople%3FnameContains%3DR%2526D%253D1%2525%2Bx%252By%25C3%25A9'],
    ['/people?nameContains=a%20b', '/bff/login?returnUrl=%2Fpeople%3FnameContains%3Da%2Bb'],
  ])('signs in and returns to the page at %s', async (address, link) => {
    server.use(http.get('/api/v1/me', () => HttpResponse.json({}, { status: 401 })))

    renderPage(<App />, address)

    expect(await screen.findByRole('link', { name: 'Sign in' })).toHaveAttribute('href', link)
  })

  it.each(['/?signin=failed', '/countries?x=1&signin=failed'])(
    'drops the failed sign-in message and returns to the home page after going home from %s',
    async (address) => {
      const user = userEvent.setup()
      server.use(http.get('/api/v1/me', () => HttpResponse.json({}, { status: 401 })))
      renderPage(<App />, address)
      await screen.findByRole('alert')

      await user.click(screen.getByRole('link', { name: 'Desic' }))

      expect(screen.queryByRole('alert')).not.toBeInTheDocument()
      expect(screen.getByRole('link', { name: 'Sign in' })).toHaveAttribute('href', '/bff/login')
    },
  )

  it('follows the address when going back to the page while signed out', async () => {
    const user = userEvent.setup()
    server.use(http.get('/api/v1/me', () => HttpResponse.json({}, { status: 401 })))
    renderPage(<App />, '/countries?x=1')
    await screen.findByRole('link', { name: 'Sign in' })

    await user.click(screen.getByRole('link', { name: 'Desic' }))
    expect(screen.getByRole('link', { name: 'Sign in' })).toHaveAttribute('href', '/bff/login')

    await go('back')
    expect(screen.getByRole('link', { name: 'Sign in' })).toHaveAttribute('href', '/bff/login?returnUrl=%2Fcountries%3Fx%3D1')
  })

  it.each([
    ['signed out', () => HttpResponse.json({}, { status: 401 })],
    ['not registered', notRegistered],
    ['another error', () => HttpResponse.json({ detail: 'The user is not active', type: 'urn:test' }, { status: 403 })],
  ])('has no menu and no link to the profile when %s, at any address', async (_, answer) => {
    server.use(
      http.get('/api/v1/me', answer),
      http.get('/api/v1/me/username-suggestion', () => HttpResponse.json({})),
    )

    renderPage(<App />, '/countries')

    await vi.waitFor(() => expect(screen.queryByText('Loading...')).not.toBeInTheDocument())
    expect(screen.queryByRole('navigation', { name: 'Main' })).not.toBeInTheDocument()
    expect(screen.queryByRole('link', { name: 'Profile' })).not.toBeInTheDocument()
    expect(screen.queryByText('No access')).not.toBeInTheDocument()
  })

  it('shows the home page to a registered user, and only loads the user', async () => {
    const requests = recordRequests()
    signedInAs(['countries.read'])

    renderPage(<App />)

    expect(await screen.findByRole('heading', { name: 'Hello ada.lovelace' })).toBeInTheDocument()
    expect(screen.getByText('Choose a page from the menu.')).toBeInTheDocument()
    expect(screen.getByRole('link', { name: 'Profile' })).toHaveAttribute('href', '/profile')
    expect(screen.getByRole('link', { name: 'Desic' })).toHaveAttribute('href', '/')
    expect(requests).toEqual([])
  })

  it('greets a registered user with a display name by it', async () => {
    server.use(http.get('/api/v1/me', () => HttpResponse.json({ ...userWithPermission, displayName: 'Ada Lovelace' })), myPerson)

    renderPage(<App />)

    expect(await screen.findByRole('heading', { name: 'Hello Ada Lovelace' })).toBeInTheDocument()
  })

  it.each([
    [[], []],
    [['people.create'], []], // creating alone shows nothing
    [['countries.read'], ['Countries']],
    [['entity-types.read'], ['Entity types']],
    [['labels.read'], ['Labels']],
    [['people.read'], ['People']],
    [['processes.read'], ['Processes']],
    [['users.read'], ['Users']],
    [['roles.read'], ['Roles']],
    [['system.manage-mode'], ['System']],
    [[...all, 'entity-types.read', 'labels.read', 'processes.read', 'system.manage-mode'], ['Countries', 'Entity types', 'Labels', 'People', 'Processes', 'Roles', 'System', 'Users']],
  ])('has the pages of the permissions %j in the menu', async (permissions, expected) => {
    signedInAs(permissions)

    renderPage(<App />)

    await screen.findByRole('heading', { name: 'Hello ada.lovelace' })
    expect(menuItems()).toEqual(expected)
  })

  it.each([[[]], [['people.create']]])('tells someone with the permissions %j to ask an administrator', async (permissions) => {
    signedInAs(permissions)

    renderPage(<App />)

    expect(await screen.findByText("You don't have access to any pages yet. Ask an administrator.")).toBeInTheDocument()
    expect(screen.queryByRole('navigation', { name: 'Main' })).not.toBeInTheDocument()
  })

  it.each([
    ['/countries', 'Countries'],
    ['/people', 'People'],
    ['/people/2', 'People'],
    ['/users', 'Users'],
  ])('marks the menu item of the page at %s', async (address, current) => {
    server.use(
      http.get('/api/v1/iso3166-countries', ({ request }) => HttpResponse.json(getCountries(request, 1))),
      http.get('/api/v1/people', ({ request }) => HttpResponse.json(getPeople(request, 1))),
      http.get('/api/v1/people/2', () => HttpResponse.json(person)),
      http.get('/api/v1/users', () => HttpResponse.json({ items: [], startIndex: 0, totalCount: 0 })),
    )
    signedInAs(all)

    renderPage(<App />, address)

    await screen.findByRole('navigation', { name: 'Main' })
    const marked = within(screen.getByRole('navigation', { name: 'Main' })).getAllByRole('link', { current: 'page' })
    expect(marked.map((link) => link.textContent)).toEqual([current])
  })

  it.each([
    ['/countries', [], 'permission countries.read'],
    ['/entity-types', [], 'permission entity-types.read'],
    ['/entity-types/e1', [], 'permission entity-types.read'],
    ['/labels', [], 'permission labels.read'],
    ['/labels/l1', [], 'permission labels.read'],
    ['/people', [], 'permission people.read'],
    ['/processes', [], 'permission processes.read'],
    ['/processes/p1', [], 'permission processes.read'],
    ['/people/2', [], 'permission people.read'],
    ['/people/new', [], 'permissions people.read and people.create'],
    ['/people/new', ['people.read'], 'permission people.create'],
    ['/people/new', ['people.create'], 'permission people.read'],
    ['/people/2/edit', [], 'permissions people.read and people.update'],
    ['/people/2/edit', ['people.read'], 'permission people.update'],
    ['/people/2/contact-details/edit', [], 'permissions people.read, people.update and people.read-contact-details'],
    ['/people/2/contact-details/edit', ['people.read', 'people.update'], 'permission people.read-contact-details'],
    ['/users', [], 'permission users.read'],
    ['/users/1', [], 'permission users.read'],
    ['/users/1/edit', [], 'permissions users.read and users.update'],
    ['/users/1/edit', ['users.read'], 'permission users.update'],
    ['/users/1/access', [], 'permissions users.read and users.read-access'],
    ['/users/1/access', ['users.read', 'users.manage-access'], 'permission users.read-access'],
    ['/roles', [], 'permission roles.read'],
    ['/roles/r1', [], 'permission roles.read'],
    ['/roles/new', [], 'permissions roles.read and roles.manage'],
    ['/roles/new', ['roles.read'], 'permission roles.manage'],
    ['/roles/r1/edit', [], 'permissions roles.read and roles.manage'],
    ['/roles/r1/edit', ['roles.read'], 'permission roles.manage'],
    ['/system', [], 'permission system.manage-mode'],
  ])('shows which permissions are missing at %s with %j, and sends no request for its data', async (address, permissions, missing) => {
    const requests = recordRequests()
    signedInAs(permissions)

    renderPage(<App />, address)

    expect(await screen.findByRole('heading', { name: 'No access' })).toBeInTheDocument()
    expect(screen.getByText(`You need the ${missing} to see this page. Ask an administrator.`)).toBeInTheDocument()
    expect(screen.queryByRole('table')).not.toBeInTheDocument()
    expect(screen.queryByRole('form')).not.toBeInTheDocument()
    expect(requests).toEqual([])
  })

  // the key of the type is the one that the api returns (SystemEntityTypes.cs)
  it.each([
    ['Label', 'labl', 'System', '/labels/9', '/api/v1/labels/9', 'labels.read'],
    ['Process', 'proc', 'Seed Application Database', '/processes/9', '/api/v1/processes/9', 'processes.read'],
  ])('leads from what a %s (%s) created to its page, but not without the permission', async (type, key, name, address, path, permission) => {
    const user = userEvent.setup()
    const by = { id: '9', name, type: { key, name: type } }
    const createdBy = { ...createdAndModified('2026-01-01T10:00:00Z'), created: { by, on: '2026-01-01T10:00:00Z' } }
    server.use(
      http.get('/api/v1/roles/r1', () => HttpResponse.json({ ...createdBy, id: 'r1', isSystem: true, name: 'Support', permissions: [] })),
      http.get(path, () => HttpResponse.json({ ...createdAndModified('2026-01-01T10:00:00Z'), id: '9', name, status: 'Completed' })),
    )
    signedInAs(['roles.read'])
    const { unmount } = renderPage(<App />, '/roles/r1')
    expect((await screen.findByText('Created')).nextElementSibling?.textContent).toMatch(new RegExp(` by ${name}$`))
    expect(screen.queryByRole('link', { name: new RegExp(name) })).not.toBeInTheDocument()
    unmount()

    signedInAs(['roles.read', permission])
    renderPage(<App />, '/roles/r1')
    await user.click((await screen.findAllByRole('link', { name: `${type} ${name}` }))[0]) // also modified by it

    expect(await screen.findByRole('heading', { name, level: 1 })).toBeInTheDocument()
    expect(window.location.pathname).toBe(address)
  })

  it.each(['/nothing', '/countries/x', '/people/2/x', '/profile/x'])('says the page is not found at %s', async (address) => {
    signedInAs(all)

    renderPage(<App />, address)

    expect(await screen.findByRole('heading', { name: 'Page not found' })).toBeInTheDocument()
    expect(menuItems()).toEqual(['Countries', 'People', 'Roles', 'Users'])
  })

  it('shows the own details with the username on the profile page', async () => {
    signedInAs(['countries.read', 'users.read'])

    renderPage(<App />, '/profile')

    expect(await screen.findByRole('heading', { name: 'Profile', level: 1 })).toBeInTheDocument()
    expect(await screen.findByText('Europe/London')).toBeInTheDocument()
    expect(within(screen.getByRole('main')).getByText('ada.lovelace')).toBeInTheDocument()
  })

  it('moves the focus to the heading and changes the title when another page is shown, but not when the application is opened', async () => {
    const user = userEvent.setup()
    server.use(http.get('/api/v1/iso3166-countries', ({ request }) => HttpResponse.json(getCountries(request, 1))))
    signedInAs(all)

    renderPage(<App />)

    const home = await screen.findByRole('heading', { name: 'Hello ada.lovelace' })
    expect(home).not.toHaveFocus()
    await vi.waitFor(() => expect(document.title).toBe('Hello ada.lovelace - Desic')) // set just after the heading is shown

    await user.click(screen.getByRole('link', { name: 'Countries' }))

    expect(await screen.findByRole('heading', { name: 'Countries' })).toHaveFocus()
    expect(document.title).toBe('Countries - Desic')

    await user.click(screen.getByRole('link', { name: 'Profile' }))

    expect(await screen.findByRole('heading', { name: 'Profile', level: 1 })).toHaveFocus()
    expect(document.title).toBe('Profile - Desic')
  })

  it('goes back from a person to the list with the browser button, and from one person to another without showing the previous values', async () => {
    const user = userEvent.setup()
    let release = () => {}
    const gate = new Promise<void>((resolve) => (release = resolve))
    let loads = 0
    server.use(
      http.get('/api/v1/people', ({ request }) => HttpResponse.json(getPeople(request, 3))),
      http.get('/api/v1/people/2', async () => {
        if (++loads > 2) await gate // the third time, so that what is shown meanwhile can be seen
        return HttpResponse.json({ ...person, displayName: 'Person 2', id: '2' })
      }),
      http.get('/api/v1/people/3', () => HttpResponse.json({ ...person, displayName: 'Person 3', id: '3' })),
    )
    signedInAs(['people.read'])
    renderPage(<App />, '/people')

    await user.click(await screen.findByRole('link', { name: 'Person 2' }))
    expect(await screen.findByRole('heading', { name: 'Person 2' })).toBeInTheDocument()
    await go('back')
    expect(await screen.findByRole('link', { name: 'Person 3' })).toBeInTheDocument()
    expect(screen.queryByRole('heading', { name: 'Person 2' })).not.toBeInTheDocument()

    // one person after the other in the history, which nothing in the application produces
    await go('forward')
    expect(await screen.findByRole('heading', { name: 'Person 2' })).toBeInTheDocument()
    window.history.pushState(null, '', '/people/3')
    await go('back')
    await go('forward')
    expect(await screen.findByRole('heading', { name: 'Person 3' })).toBeInTheDocument()
    await go('back')

    expect(screen.queryByRole('heading', { name: 'Person 3' })).not.toBeInTheDocument()
    release()
    expect(await screen.findByRole('heading', { name: 'Person 2' })).toBeInTheDocument()
  })

  it('keeps the menu when a page fails, and shows another page when it is chosen', async () => {
    const user = userEvent.setup()
    const logError = vi.spyOn(console, 'error').mockImplementation(() => {}) // react logs the error
    server.use(
      http.get('/api/v1/iso3166-countries', () => HttpResponse.json({ items: null, startIndex: 0, totalCount: 1 })), // can't be shown
      http.get('/api/v1/people', ({ request }) => HttpResponse.json(getPeople(request, 1))),
    )
    signedInAs(all)
    renderPage(<App />, '/countries')

    expect(await screen.findByRole('alert')).toHaveTextContent('Something went wrong')
    expect(menuItems()).toEqual(['Countries', 'People', 'Roles', 'Users'])
    expect(logError).toHaveBeenCalled()

    await user.click(screen.getByRole('link', { name: 'People' }))

    expect(await screen.findByRole('link', { name: 'Person 1' })).toBeInTheDocument()
    expect(screen.queryByRole('alert')).not.toBeInTheDocument()
  })

  // a list of people, and the pages of its people; they can be edited and deleted, and a person that is added gets the id 99
  function useListOfPeople(total: number) {
    const state = { total }
    const respond = ({ params }: { params: PathParams }) =>
      HttpResponse.json({ ...personWithContactDetails, displayName: `Person ${String(params.id)}`, id: String(params.id) }, { headers: { ETag: '"1"' } })
    server.use(
      http.get('/api/v1/people', ({ request }) => HttpResponse.json(getPeople(request, state.total))),
      http.get('/api/v1/people/:id', respond),
      http.put('/api/v1/people/:id', respond),
      http.put('/api/v1/people/:id/contact-details', respond),
      http.delete('/api/v1/people/:id', () => {
        state.total--
        return new HttpResponse(null, { status: 204 })
      }),
      http.post('/api/v1/people', () => HttpResponse.json({ ...person, id: '99' }, { status: 201 })),
    )
    signedInAs(['people.read', 'people.create', 'people.update', 'people.read-contact-details', 'people.delete', 'countries.read'])
    return state
  }

  const listAddress = '/people?nameContains=Person&sort=-CreatedOn&page=2'

  it('opens the page of a person that was added, and shows the list and not the form when going back', async () => {
    const user = userEvent.setup()
    let total = 1
    server.use(
      http.get('/api/v1/people', ({ request }) => HttpResponse.json(getPeople(request, total))),
      http.get('/api/v1/people/2', () => HttpResponse.json({ ...person, displayName: 'Person 2', id: '2' })),
      http.post('/api/v1/people', () => {
        total = 2
        return HttpResponse.json({ ...person, id: '2' }, { status: 201 })
      }),
    )
    signedInAs(['people.read', 'people.create'])
    renderPage(<App />, '/people')

    await user.click(await screen.findByRole('link', { name: 'Add' }))
    expect(screen.getByRole('heading', { name: 'Add person' })).toHaveFocus()
    expect(screen.queryByRole('table')).not.toBeInTheDocument()
    await user.type(screen.getByLabelText('Display name'), 'Ada')
    await user.click(screen.getByRole('button', { name: 'Save' }))

    expect(await screen.findByRole('heading', { name: 'Person 2' })).toHaveFocus()
    expect(window.location.pathname).toBe('/people/2')
    expect(screen.queryByRole('link', { name: 'Add' })).not.toBeInTheDocument()

    await go('back')

    expect(window.location.pathname).toBe('/people')
    expect(await screen.findByRole('link', { name: 'Person 2' })).toBeInTheDocument()
    expect(screen.getByRole('heading', { name: 'People' })).toHaveFocus()
  })

  it('returns to the list as it was from a person that was added', async () => {
    const user = userEvent.setup()
    useListOfPeople(30)
    renderPage(<App />, listAddress)
    await user.click(await screen.findByRole('link', { name: 'Add' }))
    await user.type(screen.getByLabelText('Display name'), 'Ada')
    await user.click(screen.getByRole('button', { name: 'Save' }))
    await screen.findByRole('heading', { name: 'Person 99' })

    await user.click(pathLink('People'))

    expect(await screen.findByText('11-20 of 30')).toBeInTheDocument()
    expect(window.location.pathname + window.location.search).toBe(listAddress)
  })

  it.each(['Cancel', 'People'])('returns to the list as it was when adding is left with %s', async (name) => {
    const user = userEvent.setup()
    useListOfPeople(30)
    renderPage(<App />, listAddress)
    await user.click(await screen.findByRole('link', { name: 'Add' }))

    await user.click(name === 'Cancel' ? screen.getByRole('button', { name }) : pathLink(name))

    expect(await screen.findByText('11-20 of 30')).toBeInTheDocument()
    expect(window.location.pathname + window.location.search).toBe(listAddress)
    expect(screen.getByRole('heading', { name: 'People' })).toHaveFocus()
  })

  it('goes back one step when Cancel is clicked twice, and leaves no copy of the list behind the back button', async () => {
    const user = userEvent.setup()
    useListOfPeople(30)
    renderPage(<App />, '/people')
    await user.click(await screen.findByRole('button', { name: 'Next' }))
    await user.click(await screen.findByRole('link', { name: 'Add' }))

    await user.dblClick(screen.getByRole('button', { name: 'Cancel' }))

    expect(await screen.findByText('11-20 of 30')).toBeInTheDocument()
    expect(window.location.search).toBe('?page=2')

    await go('back')

    expect(await screen.findByText('1-10 of 30')).toBeInTheDocument()
    expect(window.location.pathname + window.location.search).toBe('/people')
  })

  it('replaces the form by the plain list when adding is cancelled after opening its address', async () => {
    const user = userEvent.setup()
    useListOfPeople(30)
    renderPage(<App />, '/people/new')
    await screen.findByRole('heading', { name: 'Add person' })
    const steps = window.history.length

    await user.click(screen.getByRole('button', { name: 'Cancel' }))

    expect(await screen.findByText('1-10 of 30')).toBeInTheDocument()
    expect(window.location.pathname + window.location.search).toBe('/people')
    expect(window.history.length).toBe(steps)
  })

  it('shows the list after deleting a person, and going back does not open the deleted person again', async () => {
    const user = userEvent.setup()
    let total = 2
    server.use(
      http.get('/api/v1/people', ({ request }) => HttpResponse.json(getPeople(request, total))),
      http.get('/api/v1/people/2', () => HttpResponse.json({ ...person, displayName: 'Person 2', id: '2' }, { headers: { ETag: '"1"' } })),
      http.delete('/api/v1/people/2', () => {
        total = 1
        return new HttpResponse(null, { status: 204 })
      }),
    )
    signedInAs(['people.read', 'people.delete'])
    renderPage(<App />)

    await user.click(await screen.findByRole('link', { name: 'People' }))
    await user.click(await screen.findByRole('link', { name: 'Person 2' }))
    await user.click(await screen.findByRole('button', { name: 'Delete person' }))
    await user.click(screen.getByRole('button', { name: 'Delete' }))

    expect(await screen.findByRole('link', { name: 'Person 1' })).toBeInTheDocument()
    expect(screen.queryByRole('link', { name: 'Person 2' })).not.toBeInTheDocument()
    expect(screen.getByRole('heading', { name: 'People' })).toHaveFocus()

    await go('back')

    expect(window.location.pathname).toBe('/people')
    expect(screen.queryByRole('heading', { name: 'Person 2' })).not.toBeInTheDocument()
    expect(screen.getByRole('heading', { name: 'People' })).toBeInTheDocument()
  })

  it('returns to the list with its filters, order and page with the link, and the first step of the back button shows the person', async () => {
    const user = userEvent.setup()
    useListOfPeople(30)
    renderPage(<App />, listAddress)

    await user.click(await screen.findByRole('link', { name: 'Person 12' }))
    await screen.findByRole('navigation', { name: 'Breadcrumb' })
    await user.click(pathLink('People'))

    expect(await screen.findByText('11-20 of 30')).toBeInTheDocument()
    expect(window.location.pathname + window.location.search).toBe(listAddress)
    expect(screen.getByText('Name contains: Person')).toBeInTheDocument()
    expect(screen.getByRole('table', { name: 'Sorted by Created (descending)' })).toBeInTheDocument()

    await go('back')

    expect(await screen.findByRole('heading', { name: 'Person 12' })).toBeInTheDocument()
  })

  it('returns to the list of users with its filters and order from the page of a user', async () => {
    const visitor = userEvent.setup()
    signedInAs(all)
    server.use(
      http.get('/api/v1/users', () => HttpResponse.json({ items: [userItem], startIndex: 0, totalCount: 1 })),
      http.get('/api/v1/users/1', () => HttpResponse.json(userItem)),
    )
    const address = '/users?usernameContains=ada&sort=-CreatedOn'
    renderPage(<App />, address)

    await visitor.click(await screen.findByRole('link', { name: 'ada.lovelace' }))
    expect(await screen.findByText('Active')).toBeInTheDocument()
    expect(window.location.pathname).toBe('/users/1')
    await visitor.click(pathLink('Users'))

    expect(await screen.findByText('Username contains: ada')).toBeInTheDocument()
    expect(window.location.pathname + window.location.search).toBe(address)
  })

  // the person and the user of the links below, who belong together
  function usePersonWithUser(permissions: string[], displayName: string | null = 'Ada Lovelace') {
    signedInAs(permissions)
    server.use(
      http.get('/api/v1/people', () => HttpResponse.json({ items: [{ ...person, userId: '1' }], startIndex: 0, totalCount: 1 })),
      http.get('/api/v1/people/2', () => HttpResponse.json({ ...person, userId: '1' })),
      http.get('/api/v1/users', () => HttpResponse.json({ items: [userItem], startIndex: 0, totalCount: 1 })),
      http.get('/api/v1/users/1', () => HttpResponse.json({ ...userItem, displayName })),
    )
  }

  it('goes from a person to their user and back, without taking the filters of one list to the other', async () => {
    const visitor = userEvent.setup()
    usePersonWithUser(all)
    renderPage(<App />, '/people?nameContains=ada')

    await visitor.click(await screen.findByRole('link', { name: 'Ada Lovelace' }))
    await visitor.click(await screen.findByRole('link', { name: 'View user' }))

    expect(await screen.findByRole('heading', { name: 'ada.lovelace' })).toBeInTheDocument()
    expect(screen.getByRole('heading', { level: 1 })).toHaveFocus()
    expect(pathLink('Users')).toHaveAttribute('href', '/users')
    await visitor.click(screen.getByRole('link', { name: 'Ada Lovelace' }))
    expect(await screen.findByRole('link', { name: 'View user' })).toBeInTheDocument()
    expect(pathLink('People')).toHaveAttribute('href', '/people')

    await go('back')
    await go('back')

    await screen.findByRole('link', { name: 'View user' })
    expect(pathLink('People')).toHaveAttribute('href', '/people?nameContains=ada')
  })

  it.each([
    ['/people/2', ['people.read'], 'User', 'Yes ', 'Ada Lovelace'],
    ['/users/1', ['users.read'], 'Name', 'Ada Lovelace', 'Ada Lovelace'],
    ['/users/1', ['users.read'], 'Name', 'Not set', null],
  ])('shows no link at %s to someone with only %j, but %s: %s', async (address, permissions, label, text, displayName) => {
    usePersonWithUser(permissions, displayName)

    renderPage(<App />, address)

    const value = (await screen.findByText(label, { selector: 'dt' })).nextElementSibling as HTMLElement
    expect(value.textContent).toBe(text)
    expect(within(value).queryByRole('link')).not.toBeInTheDocument()
  })

  it('goes from a person to the user who created them, who created themselves', async () => {
    const visitor = userEvent.setup()
    const created = { ...person.created, by: { id: '1', name: 'ada', type: { key: 'user', name: 'User' } } } // their username at that moment
    usePersonWithUser(all)
    server.use(
      http.get('/api/v1/people/2', () => HttpResponse.json({ ...person, created })),
      http.get('/api/v1/users/1', () => HttpResponse.json({ ...userItem, created })),
    )
    renderPage(<App />, '/people/2')

    await visitor.click(await screen.findByRole('link', { name: 'User ada' }))

    expect(await screen.findByRole('heading', { name: 'ada.lovelace' })).toHaveFocus()
    expect(window.location.pathname).toBe('/users/1')
    expect(screen.getByText('Created').nextElementSibling?.textContent).toMatch(/ by ada$/)
    expect(screen.queryByRole('link', { name: 'User ada' })).not.toBeInTheDocument()
  })

  it('shows a deleted user, and asks for the user who deleted them as for any other', async () => {
    const visitor = userEvent.setup()
    signedInAs([...all, 'users.read-deleted'])
    const asked: string[] = []
    server.use(
      http.get('/api/v1/users/:id', ({ params, request }) => {
        const { pathname, search } = new URL(request.url)
        asked.push(pathname + search)
        if (params.id === '7') return HttpResponse.json({ ...userItem, id: '7', username: 'bob' })
        return search ? HttpResponse.json({ ...userItem, deleted }) : HttpResponse.json({}, { status: 404 })
      }),
    )
    renderPage(<App />, '/users/1')

    await visitor.click(await screen.findByRole('link', { name: 'User bob' }))

    expect(await screen.findByRole('heading', { name: 'bob' })).toBeInTheDocument()
    expect(screen.queryByText(/^Deleted on/)).not.toBeInTheDocument()
    expect(asked).toEqual(['/api/v1/users/1', '/api/v1/users/1?Deleted=Only', '/api/v1/users/7'])
  })

  it('goes from a deleted user to their person and back, and asks for each deleted item once per visit', async () => {
    const visitor = userEvent.setup()
    signedInAs([...all, 'people.read-deleted', 'users.read-deleted'])
    const asked: string[] = []
    const answer = (item: object) => ({ request }: { request: Request }) => {
      const { pathname, search } = new URL(request.url)
      asked.push(pathname + search)
      return search ? HttpResponse.json({ ...item, deleted }) : HttpResponse.json({}, { status: 404 })
    }
    server.use(http.get('/api/v1/users/1', answer(userItem)), http.get('/api/v1/people/2', answer({ ...person, userId: '1' })))
    renderPage(<App />, '/users/1')

    await visitor.click(await screen.findByRole('link', { name: 'Ada Lovelace' }))
    expect(await screen.findByText(/^Deleted on/)).toBeInTheDocument()
    expect(screen.getByRole('heading', { name: 'Ada Lovelace' })).toHaveFocus()
    expect(screen.getByRole('link', { name: 'View user' })).toHaveAttribute('href', '/users/1')

    await go('back')

    expect(await screen.findByRole('heading', { name: 'ada.lovelace' })).toHaveFocus()
    const [user, theirPerson] = ['/api/v1/users/1', '/api/v1/people/2'].map((path) => [path, `${path}?Deleted=Only`])
    expect(asked).toEqual([...user, ...theirPerson, ...user])
  })

  it('returns to the list with its filters, order and page after deleting a person, and going back shows it once more', async () => {
    const user = userEvent.setup()
    useListOfPeople(30)
    renderPage(<App />, listAddress)

    await user.click(await screen.findByRole('link', { name: 'Person 12' }))
    await user.click(await screen.findByRole('button', { name: 'Delete person' }))
    await user.click(screen.getByRole('button', { name: 'Delete' }))

    expect(await screen.findByText('11-20 of 29')).toBeInTheDocument()
    expect(window.location.pathname + window.location.search).toBe(listAddress)
    expect(screen.getByText('Name contains: Person')).toBeInTheDocument()

    await go('back')

    expect(await screen.findByText('11-20 of 29')).toBeInTheDocument()
    expect(screen.queryByRole('heading', { name: 'Person 12' })).not.toBeInTheDocument()
  })

  it('shows the page before when the only person of the last page is deleted', async () => {
    const user = userEvent.setup()
    useListOfPeople(11)
    renderPage(<App />, '/people?page=2')
    await user.click(await screen.findByRole('link', { name: 'Person 11' }))
    await user.click(await screen.findByRole('button', { name: 'Delete person' }))

    await user.click(screen.getByRole('button', { name: 'Delete' }))

    expect(await screen.findByText('1-10 of 10')).toBeInTheDocument()
    expect(window.location.pathname + window.location.search).toBe('/people')
    expect(screen.getByRole('button', { name: 'Next' })).toBeDisabled()
  })

  it('goes back to the plain list from a person that was opened by its address', async () => {
    const user = userEvent.setup()
    useListOfPeople(30)
    renderPage(<App />, '/people/12')

    await screen.findByRole('navigation', { name: 'Breadcrumb' })
    await user.click(pathLink('People'))

    expect(await screen.findByText('1-10 of 30')).toBeInTheDocument()
    expect(window.location.pathname + window.location.search).toBe('/people')
  })

  it.each([
    ['Edit', 'Edit person', 'Save'],
    ['Edit', 'Edit person', 'Cancel'],
    ['Edit contact details', 'Edit contact details', 'Save'],
    ['Edit contact details', 'Edit contact details', 'Cancel'],
  ])('shows the person again after %s (%s) and %s, and one step back from there is the list as it was', async (link, heading, button) => {
    const user = userEvent.setup()
    useListOfPeople(30)
    renderPage(<App />, listAddress)
    await user.click(await screen.findByRole('link', { name: 'Person 12' }))

    await user.click(await screen.findByRole('link', { name: link }))
    expect(screen.getByRole('heading', { name: heading })).toHaveFocus()
    await user.dblClick(await screen.findByRole('button', { name: button }))

    expect(await screen.findByRole('heading', { name: 'Person 12' })).toHaveFocus()
    expect(window.location.pathname).toBe('/people/12')
    expect(pathLink('People')).toHaveAttribute('href', listAddress)

    await go('back')

    expect(await screen.findByText('11-20 of 30')).toBeInTheDocument()
    expect(window.location.pathname + window.location.search).toBe(listAddress)
  })

  it('returns to the list as it was with the path of a form, also with a stop at the person', async () => {
    const user = userEvent.setup()
    useListOfPeople(30)
    renderPage(<App />, listAddress)
    await user.click(await screen.findByRole('link', { name: 'Person 12' }))
    await user.click(await screen.findByRole('link', { name: 'Edit' }))
    await screen.findByRole('form', { name: 'Edit person' })
    expect(pathLink('People')).toHaveAttribute('href', listAddress)

    await user.click(pathLink('Person 12'))
    await screen.findByRole('link', { name: 'Edit' })
    await user.click(pathLink('People'))

    expect(await screen.findByText('11-20 of 30')).toBeInTheDocument()
    expect(window.location.pathname + window.location.search).toBe(listAddress)
  })

  it.each([
    ['/people/12/edit', '/people/12', 'Person 12'],
    ['/people/12/contact-details/edit', '/people/12', 'Person 12'],
    ['/profile/edit', '/profile', 'Profile'],
    ['/profile/contact-details/edit', '/profile', 'Profile'],
  ])('replaces the form at %s by %s when it is cancelled after opening its address', async (address, parent, heading) => {
    const user = userEvent.setup()
    useListOfPeople(30)
    renderPage(<App />, address)
    await screen.findByRole('form')
    const steps = window.history.length

    await user.click(screen.getByRole('button', { name: 'Cancel' }))

    expect(await screen.findByRole('heading', { name: heading, level: 1 })).toBeInTheDocument()
    expect(window.location.pathname).toBe(parent)
    expect(window.history.length).toBe(steps)
  })

  it('opens each list from the menu with the number of items that was chosen for it', async () => {
    const user = userEvent.setup()
    const saved: string[] = []
    signedInAs(['countries.read', 'people.read'])
    server.use(
      http.get('/api/v1/people', ({ request }) => HttpResponse.json(getPeople(request, 112))),
      http.get('/api/v1/iso3166-countries', ({ request }) => HttpResponse.json(getCountries(request, 120))),
      http.put('/api/v1/me/preferences/lists/:list', ({ params }) => {
        saved.push(String(params.list))
        return new HttpResponse(null, { status: 204 })
      }),
    )
    renderPage(<App />, '/people')
    await user.selectOptions(await screen.findByRole('combobox', { name: 'Per page' }), '25')
    expect(await screen.findByText('1-25 of 112')).toBeInTheDocument()

    await user.click(screen.getByRole('link', { name: 'Countries' }))
    expect(await screen.findByText('1-10 of 120')).toBeInTheDocument()
    await user.selectOptions(screen.getByRole('combobox', { name: 'Per page' }), '50')
    expect(await screen.findByText('1-50 of 120')).toBeInTheDocument()

    await user.click(screen.getByRole('link', { name: 'People' }))
    expect(await screen.findByText('1-25 of 112')).toBeInTheDocument()
    await user.click(screen.getByRole('link', { name: 'Countries' }))
    expect(await screen.findByText('1-50 of 120')).toBeInTheDocument()
    await vi.waitFor(() => expect(saved).toEqual(['people', 'iso3166-countries']))
  })

  it('starts with the plain list when People is chosen in the menu', async () => {
    const user = userEvent.setup()
    useListOfPeople(30)
    renderPage(<App />, listAddress)
    await screen.findByText('11-20 of 30')

    await user.click(within(screen.getByRole('navigation', { name: 'Main' })).getByRole('link', { name: 'People' }))

    expect(await screen.findByText('1-10 of 30')).toBeInTheDocument()
    expect(window.location.pathname + window.location.search).toBe('/people')
    expect(screen.queryByRole('list', { name: 'Active filters' })).not.toBeInTheDocument()
  })

  // the api state that the PUT handlers change, like the real api
  function useChangeablePerson(permissions: string[]) {
    const state = { etag: 1, name: 'Old Name', otherName: 'Other Person', ifMatch: null as string | null, meRequests: 0, meFails: false }
    const body = () => ({ ...person, displayName: state.name, displayNameSource: 'User' as const })
    const respond = () => HttpResponse.json(body(), { headers: { ETag: `"${state.etag}"` } })
    const save = async (request: Request) => {
      state.ifMatch = request.headers.get('If-Match')
      if (state.ifMatch !== `"${state.etag}"`) return HttpResponse.json({}, { status: 412 })
      state.name = ((await request.json()) as { displayName: string }).displayName
      state.etag++
      return respond()
    }
    server.use(
      http.get('/api/v1/me', () => {
        state.meRequests++
        return state.meFails ? HttpResponse.json({}, { status: 500 }) : HttpResponse.json({ ...userWithPermission, displayName: state.name, permissions })
      }),
      http.get('/api/v1/me/person', respond),
      http.put('/api/v1/me/person', ({ request }) => save(request)),
      http.get('/api/v1/people/2', respond),
      http.put('/api/v1/people/2', ({ request }) => save(request)),
      http.get('/api/v1/people/3', () => HttpResponse.json({ ...person, displayName: state.otherName, id: '3' }, { headers: { ETag: '"1"' } })),
      http.put('/api/v1/people/3', () => {
        state.otherName = 'Changed Other'
        return HttpResponse.json({ ...person, displayName: state.otherName, id: '3' }, { headers: { ETag: '"2"' } })
      }),
    )
    return state
  }

  async function changeName(user: ReturnType<typeof userEvent.setup>, formName: string) {
    await user.click(await screen.findByRole('link', { name: 'Edit' }))
    const form = await screen.findByRole('form', { name: formName })
    await user.clear(within(form).getByLabelText('Display name'))
    await user.type(within(form).getByLabelText('Display name'), 'New Name')
    await user.click(within(form).getByRole('button', { name: 'Save' }))
  }

  it.each([
    ['on the profile', [], '/profile', 'Edit your details'],
    ['under People', ['people.read', 'people.update'], '/people/2', 'Edit person'],
  ])('shows the own name saved %s also in the greeting, without loading the user again', async (_, permissions, address, formName) => {
    const user = userEvent.setup()
    const state = useChangeablePerson(permissions)
    renderPage(<App />, address)

    await changeName(user, formName)
    expect(await screen.findByText('New Name', { selector: 'dd' })).toBeInTheDocument() // saved, and shown again
    await user.click(screen.getByRole('link', { name: 'Desic' }))

    expect(await screen.findByRole('heading', { name: 'Hello New Name' })).toBeInTheDocument()
    expect(state.meRequests).toBe(1)
  })

  it('saves again with the new version after the own person was saved under People and then opened on the profile', async () => {
    const user = userEvent.setup()
    const state = useChangeablePerson(['people.read', 'people.update'])
    renderPage(<App />, '/people/2')

    await changeName(user, 'Edit person')
    await screen.findByText('New Name', { selector: 'dd' })
    await user.click(screen.getByRole('link', { name: 'Profile' }))
    await user.click(await screen.findByRole('link', { name: 'Edit' }))
    await user.click(await screen.findByRole('button', { name: 'Save' }))

    expect(await screen.findByRole('link', { name: 'Edit' })).toBeInTheDocument()
    expect(state.ifMatch).toBe('"2"')
    expect(state.etag).toBe(3)
  })

  it('keeps the greeting of the saved name when the user can no longer be loaded after saving', async () => {
    const user = userEvent.setup()
    const state = useChangeablePerson([])
    renderPage(<App />, '/profile')

    await screen.findByRole('link', { name: 'Edit' })
    state.meFails = true
    await changeName(user, 'Edit your details')
    expect(await screen.findByText('New Name')).toBeInTheDocument()
    await user.click(screen.getByRole('link', { name: 'Desic' }))

    expect(await screen.findByRole('heading', { name: 'Hello New Name' })).toBeInTheDocument()
    expect(screen.queryByRole('alert')).not.toBeInTheDocument()
  })

  it('does not change the greeting when someone else is saved under People', async () => {
    const user = userEvent.setup()
    const state = useChangeablePerson(['people.read', 'people.update'])
    renderPage(<App />, '/people/3')

    await user.click(await screen.findByRole('link', { name: 'Edit' }))
    await user.click(await screen.findByRole('button', { name: 'Save' }))
    expect(await screen.findByRole('heading', { name: 'Changed Other' })).toBeInTheDocument()
    await user.click(screen.getByRole('link', { name: 'Desic' }))

    expect(await screen.findByRole('heading', { name: 'Hello Old Name' })).toBeInTheDocument()
    expect(state.meRequests).toBe(1)
  })

  it('leaves the page that was opened in the meantime when adding a person is answered later', async () => {
    const user = userEvent.setup()
    let release = () => {}
    const gate = new Promise<void>((resolve) => (release = resolve))
    let created = false
    server.use(
      http.get('/api/v1/people', ({ request }) => HttpResponse.json(getPeople(request, 1))),
      http.get('/api/v1/iso3166-countries', ({ request }) => HttpResponse.json(getCountries(request, 1))),
      http.post('/api/v1/people', async () => {
        await gate
        created = true
        return HttpResponse.json({ ...person, id: '2' }, { status: 201 })
      }),
    )
    signedInAs(['people.read', 'people.create', 'countries.read'])
    renderPage(<App />, '/people')

    await user.click(await screen.findByRole('link', { name: 'Add' }))
    await user.type(screen.getByLabelText('Display name'), 'Ada')
    await user.click(screen.getByRole('button', { name: 'Save' }))
    await user.click(screen.getByRole('link', { name: 'Countries' }))
    expect(await screen.findByRole('cell', { name: 'Country 1' })).toBeInTheDocument()
    release()

    await vi.waitFor(() => expect(created).toBe(true))
    await act(() => Promise.resolve())
    expect(window.location.pathname).toBe('/countries')
    expect(screen.getByRole('heading', { name: 'Countries' })).toBeInTheDocument()
  })

  it('keeps the form that was opened again when an earlier add of a person is answered', async () => {
    const user = userEvent.setup()
    let release = () => {}
    const gate = new Promise<void>((resolve) => (release = resolve))
    let created = false
    server.use(
      http.get('/api/v1/people', ({ request }) => HttpResponse.json(getPeople(request, 1))),
      http.get('/api/v1/iso3166-countries', ({ request }) => HttpResponse.json(getCountries(request, 1))),
      http.post('/api/v1/people', async () => {
        await gate
        created = true
        return HttpResponse.json({ ...person, id: '2' }, { status: 201 })
      }),
    )
    signedInAs(['people.read', 'people.create', 'countries.read'])
    renderPage(<App />, '/people')

    await user.click(await screen.findByRole('link', { name: 'Add' }))
    await user.type(screen.getByLabelText('Display name'), 'Ada')
    await user.click(screen.getByRole('button', { name: 'Save' }))
    await user.click(screen.getByRole('link', { name: 'Countries' }))
    expect(await screen.findByRole('cell', { name: 'Country 1' })).toBeInTheDocument()
    await user.click(screen.getByRole('link', { name: 'People' }))
    await user.click(await screen.findByRole('link', { name: 'Add' }))
    await user.type(screen.getByLabelText('Display name'), 'Half done')
    release()

    await vi.waitFor(() => expect(created).toBe(true))
    await act(() => Promise.resolve())
    expect(window.location.pathname).toBe('/people/new')
    expect(screen.getByLabelText('Display name')).toHaveValue('Half done')
  })

  it('keeps the focus on the button of a list when its next page is shown', async () => {
    const user = userEvent.setup()
    server.use(http.get('/api/v1/people', ({ request }) => HttpResponse.json(getPeople(request, 30))))
    signedInAs(['people.read'])
    renderPage(<App />, '/people')

    await user.click(await screen.findByRole('button', { name: 'Next' }))

    expect(await screen.findByText('11-20 of 30')).toBeInTheDocument()
    expect(screen.getByRole('button', { name: 'Next' })).toHaveFocus()
  })

  // the answers of one api address in turn: a failure, then the second failure, then the given answer; call it after signedInAs, later handlers take precedence
  function answersAfterTwoFailures(path: string, success: () => Response, secondFailure = () => HttpResponse.json({ title: 'Second failure' }, { status: 500 })) {
    let requests = 0
    server.use(
      http.get(path, () => {
        requests++
        return requests === 1 ? HttpResponse.json({ title: 'First failure' }, { status: 500 }) : requests === 2 ? secondFailure() : success()
      }),
    )
  }

  const personAnswer = () => HttpResponse.json({ ...person, id: '2' }, { headers: { ETag: '"1"' } })
  const emptyList = () => HttpResponse.json({ items: [], startIndex: 0, totalCount: 0 })
  it.each([
    ['/countries', '/api/v1/iso3166-countries', emptyList],
    ['/people', '/api/v1/people', emptyList],
    ['/users', '/api/v1/users', emptyList],
    ['/people/2', '/api/v1/people/2', personAnswer],
    ['/profile', '/api/v1/me/person', personAnswer],
  ])('keeps the focus on "Try again" when it fails again at %s, and moves it to the heading when it works', async (address, path, success) => {
    const user = userEvent.setup()
    signedInAs(['countries.read', 'people.read', 'users.read'])
    answersAfterTwoFailures(path, success)
    renderPage(<App />, address)

    await user.click(await screen.findByRole('button', { name: 'Try again' }))
    expect(await screen.findByText(/Second failure/)).toBeInTheDocument()
    expect(screen.getByRole('button', { name: 'Try again' })).toHaveFocus()

    await user.click(screen.getByRole('button', { name: 'Try again' }))

    await vi.waitFor(() => expect(screen.queryByRole('button', { name: 'Try again' })).not.toBeInTheDocument())
    expect(screen.getByRole('heading', { level: 1 })).toHaveFocus()
  })

  it('moves the focus to the heading when "Try again" is answered with an ended session', async () => {
    const user = userEvent.setup()
    signedInAs(['countries.read'])
    answersAfterTwoFailures('/api/v1/iso3166-countries', emptyList, () => HttpResponse.json({}, { status: 401 }))
    renderPage(<App />, '/countries')

    await user.click(await screen.findByRole('button', { name: 'Try again' }))

    expect(await screen.findByRole('link', { name: 'Sign in again' })).toBeInTheDocument()
    expect(screen.getByRole('heading', { level: 1 })).toHaveFocus()
  })

  it('does not move the focus to the heading when "Try again" works after the user clicked somewhere else', async () => {
    const user = userEvent.setup()
    let answer = () => {}
    const gate = new Promise<void>((resolve) => (answer = resolve))
    let requests = 0
    server.use(
      http.get('/api/v1/iso3166-countries', async () => {
        if (++requests === 1) return HttpResponse.json({ title: 'First failure' }, { status: 500 })
        await gate
        return HttpResponse.json({ items: [], startIndex: 0, totalCount: 0 })
      }),
    )
    signedInAs(['countries.read'])
    renderPage(<App />, '/countries')
    await user.click(await screen.findByRole('button', { name: 'Try again' }))
    await user.click(screen.getByText(/First failure/)) // plain text, so nothing has the focus; react itself would give it back to e.g. the filter button

    answer()

    await vi.waitFor(() => expect(screen.queryByRole('button', { name: 'Try again' })).not.toBeInTheDocument())
    expect(document.body).toHaveFocus()
  })

  it('leaves the page that was opened in the meantime when deleting a person is answered later', async () => {
    const user = userEvent.setup()
    let answer = () => {}
    const gate = new Promise<void>((resolve) => (answer = resolve))
    let deleted = false
    server.use(
      http.get('/api/v1/people/2', () => HttpResponse.json({ ...person, displayName: 'Person 2', id: '2' }, { headers: { ETag: '"1"' } })),
      http.get('/api/v1/iso3166-countries', ({ request }) => HttpResponse.json(getCountries(request, 1))),
      http.delete('/api/v1/people/2', async () => {
        await gate
        deleted = true
        return new HttpResponse(null, { status: 204 })
      }),
    )
    signedInAs(['people.read', 'people.delete', 'countries.read'])
    renderPage(<App />, '/people/2')

    await user.click(await screen.findByRole('button', { name: 'Delete person' }))
    await user.click(screen.getByRole('button', { name: 'Delete' }))
    await user.click(screen.getByRole('link', { name: 'Countries' }))
    expect(await screen.findByRole('cell', { name: 'Country 1' })).toBeInTheDocument()
    answer()

    await vi.waitFor(() => expect(deleted).toBe(true))
    await act(() => Promise.resolve())
    expect(window.location.pathname).toBe('/countries')
    expect(screen.getByRole('heading', { name: 'Countries' })).toBeInTheDocument()
  })

  it('signs out with a form, since the browser has to navigate to the identity provider', async () => {
    signedInAs([])

    renderPage(<App />)

    const form = (await screen.findByRole<HTMLButtonElement>('button', { name: 'Sign out' })).form
    expect(form).toHaveAttribute('action', '/bff/logout')
    expect(form).toHaveAttribute('method', 'post')
  })

  it('continues to the home page after registering', async () => {
    const user = userEvent.setup()
    let username: string | undefined
    server.use(
      http.get('/api/v1/me', () => (username ? HttpResponse.json({ id: '1', permissions: [], preferences: { lists: [] }, username }) : notRegistered())),
      http.get('/api/v1/me/username-suggestion', () => HttpResponse.json({})),
      myPerson,
      http.post<never, { username: string }>('/api/v1/me', async ({ request }) => {
        username = (await request.json()).username
        return HttpResponse.json({ id: '1', username }, { status: 201 })
      }),
    )
    renderPage(<App />)

    await user.type(await screen.findByLabelText('Username'), 'grace.hopper')
    await user.click(screen.getByRole('button', { name: 'Register' }))

    expect(await screen.findByRole('heading', { name: 'Hello grace.hopper' })).toBeInTheDocument()
  })

  it.each([
    ['the same one, who can have chosen something else in the meantime', '1', 'dark'],
    ['another one', '9', 'light'],
  ])('starts with the saved theme, and after loading the user again as %s (id %s) it is %s', async (_, id, theme) => {
    const user = userEvent.setup()
    const permissions = ['users.read', 'users.update']
    const answers = [
      { ...userWithPermission, permissions, preferences: { appearance: { mainColor: 'Teal', theme: 'Dark' }, lists: [] } },
      { ...userWithPermission, id, permissions: [...permissions, 'people.read'], preferences: { appearance: { mainColor: 'Teal', theme: 'Light' }, lists: [] } },
    ]
    server.use(
      http.get('/api/v1/me', () => HttpResponse.json(answers.shift())),
      http.get('/api/v1/users/1', () => HttpResponse.json(userItem, { headers: { ETag: '"1"' } })),
      http.put('/api/v1/users/1', () => HttpResponse.json(userItem, { headers: { ETag: '"2"' } })),
    )
    renderPage(<App />, '/users/1/edit')

    const save = await screen.findByRole('button', { name: 'Save' })
    expect(document.documentElement.dataset).toMatchObject({ mainColor: 'teal', theme: 'dark' })
    await user.click(save) // of the user themselves, which loads them again

    await vi.waitFor(() => expect(menuItems()).toEqual(['People', 'Users'])) // from the second answer
    expect(document.documentElement.dataset).toMatchObject({ mainColor: 'teal', theme })
  })

  it('shows a message instead of a blank page when something can not be rendered', async () => {
    const logError = vi.spyOn(console, 'error').mockImplementation(() => {}) // react logs the error
    server.use(http.get('/api/v1/me', () => HttpResponse.json({ ...userWithPermission, permissions: undefined })))

    renderPage(<App />)

    expect(await screen.findByRole('alert')).toHaveTextContent('Something went wrong')
    expect(screen.getByRole('link', { name: 'Start again' })).toHaveAttribute('href', '/')
    expect(screen.getByRole('button', { name: 'Sign out' })).toBeInTheDocument()
    expect(logError).toHaveBeenCalled()
  })

  // e.g. a user who was disabled, which must not look like someone who can register
  it('shows other errors, and still lets the user sign out', async () => {
    server.use(http.get('/api/v1/me', () => HttpResponse.json({ detail: 'The user is not active', type: 'urn:test' }, { status: 403 })))

    renderPage(<App />)

    expect(await screen.findByRole('alert')).toHaveTextContent('The user is not active')
    expect(screen.getByRole('button', { name: 'Sign out' })).toBeInTheDocument()
    expect(screen.queryByRole('button', { name: 'Register' })).not.toBeInTheDocument()
  })

  it('shows dates in the time zone and format of the own details, also after changing them, without loading the user again', async () => {
    const user = userEvent.setup()
    let saved = { ...person, locale: 'nl-NL', timeZone: 'Asia/Kolkata' }
    let meRequests = 0
    server.use(
      http.get('/api/v1/me', () => { meRequests++; return HttpResponse.json({ ...userWithPermission, locale: 'nl-NL', permissions: all, timeZone: 'Asia/Kolkata' }) }),
      http.get('/api/v1/me/person', () => HttpResponse.json(saved, { headers: { ETag: '"1"' } })),
      http.put('/api/v1/me/person', async ({ request }) => { saved = { ...saved, ...((await request.json()) as object) }; return HttpResponse.json(saved, { headers: { ETag: '"2"' } }) }),
      http.get('/api/v1/people', ({ request }) => HttpResponse.json(getPeople(request, 1))),
    )
    renderPage(<App />, '/people')
    expect(await screen.findByText('01-01-2026, 15:30')).toBeInTheDocument()

    await user.click(screen.getByRole('link', { name: 'Profile' }))
    await user.click(await screen.findByRole('link', { name: 'Edit' }))
    await user.type(await screen.findByLabelText('Time zone'), 'london')
    await user.click(await screen.findByRole('option', { name: /London/ }))
    await user.type(screen.getByLabelText('Locale'), 'english')
    await user.click(await screen.findByRole('option', { name: /English/ }))
    await user.click(screen.getByRole('button', { name: 'Save' }))
    await user.click(await screen.findByRole('link', { name: 'People' }))

    expect(await screen.findByText('01/01/2026, 10:00')).toBeInTheDocument()
    expect(meRequests).toBe(1)
  })
})
