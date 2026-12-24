import { screen, waitFor, within } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import { http, HttpResponse } from 'msw'
import { Route, Routes } from 'react-router'
import { describe, expect, it } from 'vitest'
import { ItemPages } from '../shared/items/itemPages'
import { deleted, pageProps, userItem } from '../test/data'
import { renderPage } from '../test/renderPage'
import { server } from '../test/server'
import { UserDetails } from './UserDetails'

function load(body: object = userItem) {
  server.use(http.get('/api/v1/users/1', () => HttpResponse.json(body)))
}

function renderDetails(permissions?: string[]) {
  return renderPage(
    <ItemPages value={(type, id) => `/${type}/${id}`}>
      <Routes>
        <Route path="/users/:id" element={<UserDetails {...pageProps(permissions)} />} />
      </Routes>
    </ItemPages>,
    '/users/1',
  )
}

const valueOf = (name: string) => screen.getByText(name).nextElementSibling?.textContent

describe('UserDetails', () => {
  it.each([
    ['who is active', {}, ['ada.lovelace', 'Ada Lovelace', 'Yes']],
    ['without a name who is not active', { displayName: undefined, isActive: false }, ['ada.lovelace', 'View person', 'No']],
  ])('shows the values of a user %s', async (_, values, expected) => {
    load({ ...userItem, ...values })

    renderDetails()

    expect(await screen.findByRole('heading', { name: 'ada.lovelace' })).toBeInTheDocument()
    expect(['Username', 'Name', 'Active'].map(valueOf)).toEqual(expected)
    expect(valueOf('Created')).toMatch(/ by System$/)
    expect(valueOf('Modified')).toMatch(/ by System$/)
    expect(screen.getAllByRole('term').at(-1)).toHaveTextContent(/^Id$/)
    expect(valueOf('Id')).toBe(`${userItem.id} `)
    expect(screen.getByRole('button', { name: 'Copy id' })).toBeInTheDocument()
    expect(within(screen.getByRole('navigation', { name: 'Breadcrumb' })).getByText('ada.lovelace')).toHaveAttribute('aria-current', 'page')
  })

  it.each([
    ['Ada Lovelace', 'Ada Lovelace'],
    [undefined, 'View person'],
  ])('links to the person of the user, with the name %s', async (displayName, text) => {
    load({ ...userItem, displayName })

    renderDetails()

    expect(await screen.findByRole('link', { name: text })).toHaveAttribute('href', '/pers/2')
  })

  it('shows the error of an unknown user, with the path to the list', async () => {
    server.use(http.get('/api/v1/users/1', () => HttpResponse.json({ detail: "User with id '1' was not found" }, { status: 404 })))

    renderDetails()

    expect(await screen.findByRole('alert')).toHaveTextContent("User with id '1' was not found")
    expect(screen.getByRole('heading', { name: 'User' })).toBeInTheDocument()
    expect(screen.getByRole('link', { name: 'Users' })).toHaveAttribute('href', '/users')
  })

  // answers like the api: a deleted user is only found when it is asked for; returns what was asked
  function useDeletedUser(values: object = {}) {
    const asked: (string | null)[] = []
    server.use(
      http.get('/api/v1/users/1', ({ request }) => {
        const option = new URL(request.url).searchParams.get('Deleted')
        asked.push(option)
        return option === 'Only' ? HttpResponse.json({ ...userItem, ...values, deleted }) : HttpResponse.json({ detail: 'Not found' }, { status: 404 })
      }),
    )
    return asked
  }

  it('shows a deleted user to who may see them, with when and by whom, and without a link to the person for who may not see deleted people', async () => {
    const asked = useDeletedUser()

    renderDetails(['users.read-deleted'])

    expect(await screen.findByRole('heading', { name: 'ada.lovelace' })).toBeInTheDocument()
    expect(screen.getByText(/^Deleted on/).textContent).toMatch(/^Deleted on .*2026.* by bob$/)
    expect(screen.getByRole('link', { name: 'User bob' })).toHaveAttribute('href', '/user/7')
    expect(valueOf('Name')).toBe('Ada Lovelace')
    expect(screen.queryByRole('link', { name: 'Ada Lovelace' })).not.toBeInTheDocument()
    expect(screen.queryByText('Active')).not.toBeInTheDocument()
    expect(screen.queryByRole('alert')).not.toBeInTheDocument()
    expect(asked).toEqual([null, 'Only'])
  })

  it('shows a deleted user without a name', async () => {
    useDeletedUser({ displayName: undefined })

    renderDetails(['users.read-deleted'])

    expect(await screen.findByText(/^Deleted on/)).toBeInTheDocument()
    expect(valueOf('Name')).toBe('Not set')
  })

  it.each([
    ['Ada Lovelace', 'Ada Lovelace'],
    [undefined, 'View person'],
  ])('links a deleted user to their person for who may see deleted people too, with the name %s', async (displayName, text) => {
    useDeletedUser({ displayName })

    renderDetails(['users.read-deleted', 'people.read-deleted'])

    expect(await screen.findByRole('link', { name: text })).toHaveAttribute('href', '/pers/2')
  })

  it('does not show that there is no such user while it asks for a deleted one', async () => {
    const asked: string[] = []
    server.use(
      http.get('/api/v1/users/1', ({ request }) => {
        asked.push(new URL(request.url).search)
        return asked.length === 1 ? HttpResponse.json({}, { status: 404 }) : new Promise<never>(() => {})
      }),
    )

    renderDetails(['users.read-deleted'])

    await waitFor(() => expect(asked).toEqual(['', '?Deleted=Only']))
    expect(screen.queryByRole('alert')).not.toBeInTheDocument()
  })

  it('does not ask for a deleted user without the permission', async () => {
    const asked = useDeletedUser()

    renderDetails(['users.read', 'people.read-deleted'])

    expect(await screen.findByRole('alert')).toHaveTextContent('Not found')
    expect(asked).toEqual([null])
  })

  it.each([200, 403, 500])('does not ask for a deleted user after a %i', async (status) => {
    const asked: string[] = []
    server.use(
      http.get('/api/v1/users/1', ({ request }) => {
        asked.push(new URL(request.url).search)
        return HttpResponse.json(status === 200 ? userItem : { title: 'Failed' }, { status })
      }),
    )

    renderDetails(['users.read-deleted'])

    await screen.findByText(status === 200 ? 'Active' : 'Failed')
    expect(asked).toEqual([''])
    expect(screen.queryByText(/^Deleted/)).not.toBeInTheDocument()
  })

  it.each([403, 500])('shows the error when asking for a deleted user fails with a %i', async (status) => {
    server.use(http.get('/api/v1/users/1', ({ request }) => (request.url.endsWith('Deleted=Only') ? HttpResponse.json({ detail: 'Refused' }, { status }) : HttpResponse.json({ detail: 'Not found' }, { status: 404 }))))

    renderDetails(['users.read-deleted'])

    expect(await screen.findByRole('alert')).toHaveTextContent(/^Refused/)
    expect(screen.getByRole('button', { name: 'Try again' })).toBeInTheDocument()
  })

  it('asks for the deleted user again with "Try again"', async () => {
    const user = userEvent.setup()
    const asked: string[] = []
    server.use(
      http.get('/api/v1/users/1', ({ request }) => {
        asked.push(new URL(request.url).search)
        return asked.length < 3 ? HttpResponse.json({}, { status: asked.length === 1 ? 404 : 500 }) : HttpResponse.json({ ...userItem, deleted: userItem.created })
      }),
    )
    renderDetails(['users.read-deleted'])

    await user.click(await screen.findByRole('button', { name: 'Try again' }))

    expect(await screen.findByRole('heading', { name: 'ada.lovelace' })).toHaveFocus()
    expect(asked).toEqual(['', '?Deleted=Only', '?Deleted=Only'])
  })

  it('shows one error when there is no deleted user either', async () => {
    server.use(http.get('/api/v1/users/1', ({ request }) => HttpResponse.json({ detail: request.url.endsWith('Deleted=Only') ? 'Not found either' : 'Not found' }, { status: 404 })))

    renderDetails(['users.read-deleted'])

    expect(await screen.findByRole('alert')).toHaveTextContent(/^Not found either/)
  })
})
