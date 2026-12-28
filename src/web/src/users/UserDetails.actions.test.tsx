import { screen, within } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import { http, HttpResponse } from 'msw'
import { describe, expect, it, vi } from 'vitest'
import App from '../app/App'
import { deleted, userItem, userWithPermission } from '../test/data'
import { renderPage } from '../test/renderPage'
import { server } from '../test/server'

const all = ['users.read', 'users.read-deleted', 'users.update', 'users.disable', 'users.delete', 'users.manage-access', 'users.read-access']

// a small api with one user, who is also the signed-in user when own is true; id is the one in the address
function start({ id = '1', item = {}, own = false, permissions = all }: { id?: string; item?: object; own?: boolean; permissions?: string[] } = {}) {
  const requests: string[] = []
  let isActive = true
  let isOver = false // the own user is disabled or deleted
  server.use(
    http.get('/api/v1/me', () => (isOver ? HttpResponse.json({ detail: 'The user is not active' }, { status: 403 }) : HttpResponse.json({ ...userWithPermission, id: own ? id.toLowerCase() : '9', permissions }))),
    http.get('/api/v1/users', () => HttpResponse.json({ items: [], startIndex: 0, totalCount: 0 })),
    http.get(`/api/v1/users/${id}`, () => HttpResponse.json({ ...userItem, id: id.toLowerCase(), isActive, ...item }, { headers: { ETag: '"1"' } })),
    http.put(`/api/v1/users/${id}/disabled`, async ({ request }) => {
      requests.push(`disable${await request.text()}`)
      isActive = false
      isOver = own
      return new HttpResponse(null, { status: 204 })
    }),
    http.delete(`/api/v1/users/${id}/disabled`, () => {
      requests.push('enable')
      isActive = true
      return new HttpResponse(null, { status: 204 })
    }),
    http.delete(`/api/v1/users/${id}`, () => {
      requests.push('delete')
      isOver = own
      return new HttpResponse(null, { status: 204 })
    }),
  )
  renderPage(<App />, `/users/${id}`)
  return requests
}

const refuse = (detail: string, status: number) => () => {
  ;(document.activeElement as HTMLElement).blur() // as a browser does when a button that has the focus is disabled, but jsdom doesn't
  return HttpResponse.json({ detail }, { status })
}

// everything that changes the user
const changes = () => [...screen.queryAllByRole('link', { name: /^(Edit|Access)$/ }), ...screen.queryAllByRole('button', { name: /^(Disable|Enable|Delete user)$/ })].map((x) => x.textContent)

describe('UserDetails, changing the user', () => {
  it.each([
    [['users.read', 'users.update'], {}, ['Edit']],
    [['users.read', 'users.update'], { isActive: false }, ['Edit']],
    [['users.read', 'users.disable'], {}, ['Disable']],
    [['users.read', 'users.disable'], { isActive: false }, ['Enable']],
    [['users.read', 'users.delete'], {}, ['Delete user']],
    [['users.read', 'users.read-access'], {}, ['Access']],
    [['users.read', 'people.update', 'people.delete', 'roles.manage', 'users.manage-access'], {}, []],
    [all, {}, ['Edit', 'Access', 'Disable', 'Delete user']],
    [all, { deleted }, []], // the api refuses every change of a deleted user
  ])('has the buttons of the permissions %j for a user with %j: %j', async (permissions, item, expected) => {
    start({ item, permissions })

    expect(await screen.findByRole('button', { name: 'Copy id' })).toBeInTheDocument()
    expect(changes()).toEqual(expected)
  })

  it('disables after a question and enables without one, and continues at the heading both times', async () => {
    const user = userEvent.setup()
    const requests = start()

    await user.click(await screen.findByRole('button', { name: 'Disable' }))
    expect(screen.getByText("Disable ada.lovelace? They can't use the site until they are enabled again.")).toHaveFocus()
    await user.click(screen.getByRole('button', { name: 'Cancel' }))
    expect(screen.getByRole('button', { name: 'Disable' })).toHaveFocus()
    expect(requests).toEqual([])
    await user.click(screen.getByRole('button', { name: 'Disable' }))
    await user.click(screen.getByRole('button', { name: 'Disable' })) // the one of the question

    const enable = await screen.findByRole('button', { name: 'Enable' })
    expect(screen.getByText('Active').nextElementSibling).toHaveTextContent('No')
    expect(screen.getByRole('heading', { level: 1 })).toHaveFocus()
    await user.click(enable)
    expect(await screen.findByRole('button', { name: 'Disable' })).toBeInTheDocument()
    expect(screen.getByRole('heading', { level: 1 })).toHaveFocus()
    expect(requests).toEqual(['disable', 'enable'])
  })

  it('leaves the focus alone when another page was opened before the user is enabled', async () => {
    const user = userEvent.setup()
    let answer = () => {}
    const waiting = new Promise<void>((resolve) => (answer = resolve))
    const answered = vi.fn()
    start({ item: { isActive: false } })
    server.use(
      http.delete('/api/v1/users/1/disabled', async () => {
        await waiting
        setTimeout(answered, 50) // after the page got the answer
        return new HttpResponse(null, { status: 204 })
      }),
    )

    await user.click(await screen.findByRole('button', { name: 'Enable' }))
    await user.click(within(screen.getByRole('navigation', { name: 'Breadcrumb' })).getByRole('link', { name: 'Users' }))
    await user.click(await screen.findByRole('button', { name: 'Filter' }))
    const field = screen.getByRole('combobox', { name: 'Filter by' })
    field.focus()
    answer()

    await vi.waitFor(() => expect(answered).toHaveBeenCalled())
    expect(field).toHaveFocus()
  })

  it('asks one question at a time, and none while the api still answers one', async () => {
    const user = userEvent.setup()
    let answer = () => {}
    const waiting = new Promise<void>((resolve) => (answer = resolve))
    start()
    server.use(
      http.delete('/api/v1/users/1', async () => {
        await waiting
        return HttpResponse.json({ detail: 'Try later' }, { status: 409 })
      }),
    )

    await user.click(await screen.findByRole('button', { name: 'Disable' }))
    await user.click(screen.getByRole('button', { name: 'Delete user' }))
    expect(screen.queryByText(/^Disable ada/)).not.toBeInTheDocument()
    expect(screen.getByText(/^Delete ada/)).toHaveFocus()
    await user.click(screen.getByRole('button', { name: 'Delete' }))
    await user.click(screen.getByRole('button', { name: 'Disable' }))
    expect(screen.queryByText(/^Disable ada/)).not.toBeInTheDocument()
    answer()

    expect(await screen.findByRole('alert')).toHaveTextContent('Try later')
    expect(screen.getByText(/^Delete ada/)).toBeInTheDocument()
    await user.click(screen.getByRole('button', { name: 'Disable' })) // now it is possible, without the error of the other one
    expect(screen.getByText(/^Disable ada/)).toBeInTheDocument()
    expect(screen.queryByRole('alert')).not.toBeInTheDocument()
  })

  it('goes to the list after deleting the user, with a question that says what is lost', async () => {
    const user = userEvent.setup()
    const requests = start()

    await user.click(await screen.findByRole('button', { name: 'Delete user' }))
    expect(screen.getByText("Delete ada.lovelace? This can't be undone. Their person and contact details are deleted too, and their login can't register again.")).toHaveFocus()
    expect(requests).toEqual([])
    await user.click(screen.getByRole('button', { name: 'Delete' }))

    const heading = await screen.findByRole('heading', { name: 'Users' })
    await vi.waitFor(() => expect(heading).toHaveFocus())
    expect(window.location.pathname).toBe('/users')
    expect(requests).toEqual(['delete'])
  })

  it.each([
    ['Disable', 'Disable', '1'],
    ['Delete user', 'Delete', '1'],
    ['Disable', 'Disable', 'A1'], // the api finds the user with capitals too
  ])('"%s" says that it is about yourself, and then reads your permissions again', async (button, confirm, id) => {
    const user = userEvent.setup()
    start({ id, own: true })

    await user.click(await screen.findByRole('button', { name: button }))
    expect(screen.getByText(/ This is you: you can't use this site afterwards\.$/)).toHaveFocus()
    await user.click(screen.getByRole('button', { name: confirm }))

    expect(await screen.findByText('The user is not active')).toBeInTheDocument()
  })

  it.each([
    ['Disable', 'Disable', http.put, '/api/v1/users/1/disabled'],
    ['Delete user', 'Delete', http.delete, '/api/v1/users/1'],
  ])('"%s" shows why that is not possible for the last administrator', async (button, confirm, method, path) => {
    const user = userEvent.setup()
    start({ own: true })
    server.use(method(path, refuse('This is the last administrator who can sign in', 409)))

    await user.click(await screen.findByRole('button', { name: button }))
    await user.click(screen.getByRole('button', { name: confirm }))

    expect(await screen.findByRole('alert')).toHaveTextContent('This is the last administrator who can sign in')
    await vi.waitFor(() => expect(screen.getByRole('button', { name: confirm })).toHaveFocus())
    expect(screen.getByRole('heading', { name: 'ada.lovelace' })).toBeInTheDocument()
  })

  it('shows why the api refuses to enable the user, and continues at the button', async () => {
    const user = userEvent.setup()
    start({ item: { isActive: false } })
    server.use(http.delete('/api/v1/users/1/disabled', refuse('Only administrators can change an administrator', 403)))

    await user.click(await screen.findByRole('button', { name: 'Enable' }))

    expect(await screen.findByRole('alert')).toHaveTextContent('Only administrators can change an administrator')
    await vi.waitFor(() => expect(screen.getByRole('button', { name: 'Enable' })).toHaveFocus())
  })
})
