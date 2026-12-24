import { screen, within } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import { http, HttpResponse } from 'msw'
import { describe, expect, it, vi } from 'vitest'
import App from '../app/App'
import { userItem, userWithPermission } from '../test/data'
import { renderPage } from '../test/renderPage'
import { server } from '../test/server'

// the page with the rest of the site, for the signed-in user with this id; returns the usernames that were sent, and how often the signed-in user was read
function start(ownId: string, id = '1') {
  const sent: unknown[] = []
  const reads = { me: 0 }
  let username = userItem.username
  server.use(
    http.get('/api/v1/me', () => {
      reads.me++
      return HttpResponse.json({ ...userWithPermission, id: ownId, permissions: ['users.read', 'users.update'] })
    }),
    http.get(`/api/v1/users/${id}`, () => HttpResponse.json({ ...userItem, id: id.toLowerCase(), username }, { headers: { ETag: '"1"' } })),
    http.put(`/api/v1/users/${id}`, async ({ request }) => {
      const body = (await request.json()) as { username: string }
      sent.push(body, request.headers.get('If-Match'))
      username = body.username
      return HttpResponse.json({ ...userItem, id: id.toLowerCase(), username }, { headers: { ETag: '"2"' } })
    }),
  )
  renderPage(<App />, `/users/${id}/edit`)
  return { reads, sent }
}

describe('EditUser', () => {
  it.each([
    ['someone else', '9', 1],
    ['yourself', '1', 2], // the profile shows the username
    ['yourself, with an id with capitals in the address', 'a1', 2, 'A1'],
  ])('changes the username of %s, and only then reads the signed-in user again', async (_, ownId, expectedReads, id = '1') => {
    const user = userEvent.setup()
    const { reads, sent } = start(ownId, id)

    const field = await screen.findByRole('textbox', { name: 'Username' })
    expect(field).toHaveValue('ada.lovelace')
    expect(field).toHaveAccessibleDescription('Someone else can register with the old username afterwards.')
    const path = within(screen.getByRole('navigation', { name: 'Breadcrumb' }))
    expect(path.getByRole('link', { name: 'Users' })).toHaveAttribute('href', '/users')
    expect(path.getByRole('link', { name: 'ada.lovelace' })).toHaveAttribute('href', `/users/${id}`)
    await user.clear(field)
    await user.type(field, 'countess')
    await user.click(screen.getByRole('button', { name: 'Save' }))

    expect(await screen.findByRole('heading', { name: 'countess' })).toBeInTheDocument()
    expect(sent).toEqual([{ username: 'countess' }, '"1"'])
    await vi.waitFor(() => expect(reads.me).toBe(expectedReads))
  })

  it('checks the username with the rules of the api, without sending it', async () => {
    const user = userEvent.setup()
    const { sent } = start('9')
    const field = await screen.findByRole('textbox', { name: 'Username' })

    await user.type(field, ' x')
    await user.click(screen.getByRole('button', { name: 'Save' }))

    expect(field).toHaveAccessibleDescription(/Username can only have letters \(a-z\), digits, and \. _ - between them$/)
    expect(sent).toEqual([])
  })

  it('shows at the field that the username is taken', async () => {
    const user = userEvent.setup()
    start('9')
    server.use(http.put('/api/v1/users/1', () => HttpResponse.json({ detail: "The username 'countess' is taken" }, { status: 409 })))
    const field = await screen.findByRole('textbox', { name: 'Username' })

    await user.click(screen.getByRole('button', { name: 'Save' }))

    await vi.waitFor(() => expect(field).toHaveFocus())
    expect(field).toHaveAccessibleDescription(/The username 'countess' is taken$/)
  })
})
