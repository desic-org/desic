import { render, screen, within } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import { http, HttpResponse } from 'msw'
import { afterEach, describe, expect, it, vi } from 'vitest'
import { problemTypes } from './api'
import App from './App'
import { getCountries, getPeople, person, userWithPermission } from './test/data'
import { server } from './test/server'

const myPerson = http.get('/api/v1/me/person', () => HttpResponse.json(person, { headers: { ETag: '"1"' } }))
const notRegistered = () => HttpResponse.json({ type: problemTypes.userNotRegistered }, { status: 403 })

describe('App', () => {
  afterEach(() => {
    vi.restoreAllMocks()
    window.history.replaceState(null, '', '/')
  })

  it('lets someone who is not signed in sign in', async () => {
    server.use(http.get('/api/v1/me', () => HttpResponse.json({}, { status: 401 })))

    render(<App />)

    expect(await screen.findByRole('link', { name: 'Sign in' })).toHaveAttribute('href', '/bff/login')
    expect(screen.queryByRole('button', { name: 'Sign out' })).not.toBeInTheDocument()
    expect(screen.queryByRole('alert')).not.toBeInTheDocument()
  })

  it('shows that signing in failed', async () => {
    window.history.replaceState(null, '', '/?signin=failed')
    server.use(http.get('/api/v1/me', () => HttpResponse.json({}, { status: 401 })))

    render(<App />)

    expect(await screen.findByRole('alert')).toHaveTextContent('Signing in did not work')
  })

  it('shows the home page to a registered user', async () => {
    server.use(
      http.get('/api/v1/me', () => HttpResponse.json(userWithPermission)),
      myPerson,
      http.get('/api/v1/iso3166-countries', ({ request }) => HttpResponse.json(getCountries(request, 1))),
    )

    render(<App />)

    expect(await screen.findByRole('heading', { name: 'Hello ada.lovelace' })).toBeInTheDocument()
    expect(await screen.findByRole('cell', { name: 'Country 1' })).toBeInTheDocument()
  })

  it('greets a registered user with a display name by it', async () => {
    server.use(
      http.get('/api/v1/me', () => HttpResponse.json({ ...userWithPermission, displayName: 'Ada Lovelace' })),
      myPerson,
      http.get('/api/v1/iso3166-countries', ({ request }) => HttpResponse.json(getCountries(request, 1))),
    )

    render(<App />)

    expect(await screen.findByRole('heading', { name: 'Hello Ada Lovelace' })).toBeInTheDocument()
  })

  // the api state that the PUT handlers change, like the real api
  function useChangeablePerson(permissions: string[]) {
    const state = { etag: 1, name: 'Old Name', ifMatch: null as string | null, meRequests: 0, meFails: false }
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
      http.get('/api/v1/people', ({ request }) => HttpResponse.json(getPeople(request, 3))),
      http.get('/api/v1/people/2', respond),
      http.put('/api/v1/people/2', ({ request }) => save(request)),
    )
    return state
  }

  async function changeName(user: ReturnType<typeof userEvent.setup>, section: HTMLElement, formName: string) {
    await user.click(within(section).getByRole('button', { name: 'Edit' }))
    const form = screen.getByRole('form', { name: formName })
    await user.clear(within(form).getByLabelText('Display name'))
    await user.type(within(form).getByLabelText('Display name'), 'New Name')
    await user.click(within(form).getByRole('button', { name: 'Save' }))
  }

  it('shows the name saved under Your details also in the greeting', async () => {
    const user = userEvent.setup()
    const state = useChangeablePerson([])
    render(<App />)

    const section = (await screen.findByRole('heading', { name: 'Your details' })).closest('section')!
    expect(await screen.findByRole('heading', { name: 'Hello Old Name' })).toBeInTheDocument()
    await within(section).findByRole('button', { name: 'Edit' })
    await changeName(user, section, 'Edit your details')

    expect(await screen.findByRole('heading', { name: 'Hello New Name' })).toBeInTheDocument()
    expect(within(section).getByText('New Name')).toBeInTheDocument()
    expect(within(section).getByRole('button', { name: 'Edit' })).toHaveFocus()
    expect(state.meRequests).toBe(1) // the greeting takes the saved name, it does not load the user again
  })

  it('keeps the page with the new greeting when the user can no longer be loaded after saving', async () => {
    const user = userEvent.setup()
    const state = useChangeablePerson([])
    render(<App />)

    const section = (await screen.findByRole('heading', { name: 'Your details' })).closest('section')!
    expect(await screen.findByRole('heading', { name: 'Hello Old Name' })).toBeInTheDocument()
    await within(section).findByRole('button', { name: 'Edit' })
    state.meFails = true
    await changeName(user, section, 'Edit your details')

    expect(await screen.findByRole('heading', { name: 'Hello New Name' })).toBeInTheDocument()
    expect(within(section).getByText('New Name')).toBeInTheDocument()
    expect(screen.queryByRole('alert')).not.toBeInTheDocument()
  })

  it('shows the values saved for the own person under People also in the greeting and under Your details, which saves with the new version', async () => {
    const user = userEvent.setup()
    const state = useChangeablePerson(['people.read', 'people.update'])
    render(<App />)

    await user.click(await screen.findByRole('button', { name: 'Person 2' }))
    const details = (await screen.findByRole('heading', { name: 'Old Name', level: 2 })).closest('section')!
    const own = () => screen.getByRole('heading', { name: 'Your details' }).closest('section')! // loaded again, so a new element
    await changeName(user, details, 'Edit person')

    expect(await screen.findByRole('heading', { name: 'Hello New Name' })).toBeInTheDocument()
    await vi.waitFor(() => expect(within(own()).getByText('New Name')).toBeInTheDocument())
    expect(within(details).getByRole('button', { name: 'Edit' })).toHaveFocus()

    await user.click(within(own()).getByRole('button', { name: 'Edit' }))
    await user.click(screen.getByRole('button', { name: 'Save' }))
    expect(await within(own()).findByRole('button', { name: 'Edit' })).toBeInTheDocument()
    expect(state.ifMatch).toBe('"2"')
    expect(state.etag).toBe(3)
    expect(state.meRequests).toBe(1)
  })

  it('signs out with a form, since the browser has to navigate to the identity provider', async () => {
    server.use(
      http.get('/api/v1/me', () => HttpResponse.json({ ...userWithPermission, permissions: [] })),
      myPerson,
    )

    render(<App />)

    const form = (await screen.findByRole<HTMLButtonElement>('button', { name: 'Sign out' })).form
    expect(form).toHaveAttribute('action', '/bff/logout')
    expect(form).toHaveAttribute('method', 'post')
  })

  it('shows which permission is missing instead of the countries', async () => {
    server.use(
      http.get('/api/v1/me', () => HttpResponse.json({ ...userWithPermission, permissions: [] })),
      myPerson,
    )

    render(<App />)

    expect(await screen.findByText(/You need the permission countries.read/)).toBeInTheDocument()
    expect(screen.getByText('Your permissions: none')).toBeInTheDocument()
    expect(screen.queryByRole('table')).not.toBeInTheDocument()
  })

  it('only shows the users to someone who can read them', async () => {
    let permissions: string[] = []
    server.use(
      http.get('/api/v1/me', () => HttpResponse.json({ ...userWithPermission, permissions })),
      myPerson,
      http.get('/api/v1/users', () => HttpResponse.json({ items: [], startIndex: 0, totalCount: 0 })),
    )

    const { unmount } = render(<App />)

    expect(await screen.findByRole('heading', { name: 'Countries' })).toBeInTheDocument()
    expect(screen.queryByRole('heading', { name: 'Users' })).not.toBeInTheDocument()

    unmount()
    permissions = ['users.read']
    render(<App />)

    expect(await screen.findByRole('heading', { name: 'Users' })).toBeInTheDocument()
    expect(await screen.findByText('No users found')).toBeInTheDocument()
  })

  it('only shows the people to someone who can read them, and the add button to someone who can create them', async () => {
    let permissions: string[] = []
    server.use(
      http.get('/api/v1/me', () => HttpResponse.json({ ...userWithPermission, permissions })),
      myPerson,
      http.get('/api/v1/people', ({ request }) => HttpResponse.json(getPeople(request, 1))),
    )

    const first = render(<App />)

    expect(await screen.findByRole('heading', { name: 'Countries' })).toBeInTheDocument()
    expect(screen.queryByRole('heading', { name: 'People' })).not.toBeInTheDocument()
    expect(screen.queryByRole('button', { name: 'Add person' })).not.toBeInTheDocument()

    first.unmount()
    permissions = ['people.create'] // creating alone shows nothing
    const second = render(<App />)

    expect(await screen.findByRole('heading', { name: 'Countries' })).toBeInTheDocument()
    expect(screen.queryByRole('heading', { name: 'People' })).not.toBeInTheDocument()
    expect(screen.queryByRole('button', { name: 'Add person' })).not.toBeInTheDocument()

    second.unmount()
    permissions = ['people.read']
    const third = render(<App />)

    expect(await screen.findByRole('heading', { name: 'People' })).toBeInTheDocument()
    expect(await screen.findByRole('button', { name: 'Person 1' })).toBeInTheDocument()
    expect(screen.queryByRole('button', { name: 'Add person' })).not.toBeInTheDocument()

    third.unmount()
    permissions = ['people.read', 'people.create']
    render(<App />)

    expect(await screen.findByRole('button', { name: 'Add person' })).toBeInTheDocument()
  })

  it('opens the details of a person that was added, and shows them in the list again when going back', async () => {
    const user = userEvent.setup()
    let total = 1
    server.use(
      http.get('/api/v1/me', () => HttpResponse.json({ ...userWithPermission, permissions: ['people.read', 'people.create'] })),
      myPerson,
      http.get('/api/v1/people', ({ request }) => HttpResponse.json(getPeople(request, total))),
      http.get('/api/v1/people/2', () => HttpResponse.json({ ...person, displayName: 'Person 2', id: '2' })),
      http.post('/api/v1/people', () => {
        total = 2
        return HttpResponse.json({ ...person, id: '2' }, { status: 201 })
      }),
    )
    render(<App />)

    await user.click(await screen.findByRole('button', { name: 'Add person' }))
    await user.click(screen.getByRole('button', { name: 'Save' }))

    expect(await screen.findByRole('heading', { name: 'Person 2' })).toHaveFocus()
    expect(screen.queryByRole('button', { name: 'Add person' })).not.toBeInTheDocument()

    await user.click(screen.getByRole('button', { name: 'Back to the list' }))

    expect(await screen.findByRole('button', { name: 'Person 2' })).toBeInTheDocument()
    expect(screen.getByRole('heading', { name: 'People' })).toHaveFocus()
  })

  it('shows the details of the chosen person instead of the list, and goes back to it', async () => {
    const user = userEvent.setup()
    server.use(
      http.get('/api/v1/me', () => HttpResponse.json({ ...userWithPermission, permissions: ['people.read'] })),
      myPerson,
      http.get('/api/v1/people', ({ request }) => HttpResponse.json(getPeople(request, 3))),
      http.get('/api/v1/people/2', () => HttpResponse.json({ ...person, displayName: 'Person 2', id: '2' })),
    )
    render(<App />)

    await user.click(await screen.findByRole('button', { name: 'Person 2' }))

    expect(await screen.findByRole('heading', { name: 'Person 2' })).toHaveFocus()
    expect(screen.queryByRole('table', { name: /Sorted by/ })).not.toBeInTheDocument()

    await user.click(screen.getByRole('button', { name: 'Back to the list' }))

    expect(await screen.findByRole('button', { name: 'Person 3' })).toBeInTheDocument()
    expect(screen.queryByRole('heading', { name: 'Person 2' })).not.toBeInTheDocument()
    expect(screen.getByRole('heading', { name: 'People' })).toHaveFocus()
  })

  it('shows the list again, without the deleted person, after deleting', async () => {
    const user = userEvent.setup()
    let total = 2
    server.use(
      http.get('/api/v1/me', () => HttpResponse.json({ ...userWithPermission, permissions: ['people.read', 'people.delete'] })),
      myPerson,
      http.get('/api/v1/people', ({ request }) => HttpResponse.json(getPeople(request, total))),
      http.get('/api/v1/people/2', () => HttpResponse.json({ ...person, displayName: 'Person 2', id: '2' }, { headers: { ETag: '"1"' } })),
      http.delete('/api/v1/people/2', () => {
        total = 1
        return new HttpResponse(null, { status: 204 })
      }),
    )
    render(<App />)

    await user.click(await screen.findByRole('button', { name: 'Person 2' }))
    await user.click(await screen.findByRole('button', { name: 'Delete person' }))
    await user.click(screen.getByRole('button', { name: 'Delete' }))

    expect(await screen.findByRole('button', { name: 'Person 1' })).toBeInTheDocument()
    expect(screen.queryByRole('button', { name: 'Person 2' })).not.toBeInTheDocument()
    expect(screen.getByRole('heading', { name: 'People' })).toHaveFocus()
  })

  it('continues to the home page after registering', async () => {
    const user = userEvent.setup()
    let username: string | undefined
    server.use(
      http.get('/api/v1/me', () => (username ? HttpResponse.json({ id: '1', permissions: [], username }) : notRegistered())),
      myPerson,
      http.post<never, { username: string }>('/api/v1/me', async ({ request }) => {
        username = (await request.json()).username
        return HttpResponse.json({ id: '1', username }, { status: 201 })
      }),
    )
    render(<App />)

    await user.type(await screen.findByLabelText('Username'), 'grace.hopper')
    await user.click(screen.getByRole('button', { name: 'Register' }))

    expect(await screen.findByRole('heading', { name: 'Hello grace.hopper' })).toBeInTheDocument()
  })

  it('shows a message instead of a blank page when something can not be rendered', async () => {
    const logError = vi.spyOn(console, 'error').mockImplementation(() => {}) // react logs the error
    server.use(http.get('/api/v1/me', () => HttpResponse.json({ ...userWithPermission, permissions: undefined })))

    render(<App />)

    expect(await screen.findByRole('alert')).toHaveTextContent('Something went wrong')
    expect(screen.getByRole('link', { name: 'Start again' })).toHaveAttribute('href', '/')
    expect(screen.getByRole('button', { name: 'Sign out' })).toBeInTheDocument()
    expect(logError).toHaveBeenCalled()
  })

  // e.g. a user who was disabled, which must not look like someone who can register
  it('shows other errors, and still lets the user sign out', async () => {
    server.use(http.get('/api/v1/me', () => HttpResponse.json({ detail: 'The user is not active', type: 'urn:test' }, { status: 403 })))

    render(<App />)

    expect(await screen.findByRole('alert')).toHaveTextContent('The user is not active')
    expect(screen.getByRole('button', { name: 'Sign out' })).toBeInTheDocument()
    expect(screen.queryByRole('button', { name: 'Register' })).not.toBeInTheDocument()
  })
})
