import { screen, within } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import { http, HttpResponse } from 'msw'
import { Route, Routes } from 'react-router'
import { describe, expect, it, vi } from 'vitest'
import { createdAndModified } from '../test/data'
import { renderPage } from '../test/renderPage'
import { server } from '../test/server'
import { EditRole } from './EditRole'

const role = { ...createdAndModified('2026-01-01T10:00:00Z'), id: 'r1', isSystem: false, name: 'Support', permissions: ['people.read'] }

function renderForm() {
  renderPage(
    <Routes>
      <Route path="/roles/:id/edit" element={<EditRole />} />
    </Routes>,
    '/roles/r1/edit',
  )
}

describe('EditRole', () => {
  it('has a form with the name, and a path to the role and the list', async () => {
    server.use(http.get('/api/v1/roles/r1', () => HttpResponse.json(role, { headers: { ETag: '"1"' } })))
    renderForm()

    expect(await screen.findByRole('form', { name: 'Edit role' })).toBeInTheDocument()
    expect(screen.getByRole('heading', { name: 'Edit role', level: 1 })).toBeInTheDocument()
    expect(screen.getByRole('textbox', { name: 'Name' })).toHaveValue('Support')
    const path = within(screen.getByRole('navigation', { name: 'Breadcrumb' }))
    expect(path.getByRole('link', { name: 'Roles' })).toHaveAttribute('href', '/roles')
    expect(path.getByRole('link', { name: 'Support' })).toHaveAttribute('href', '/roles/r1')
  })

  it('does not save an old name over the one of someone else, but after "Reload" it saves with the new version', async () => {
    const user = userEvent.setup()
    let [name, etag] = ['Support', '"1"']
    const sent: unknown[] = []
    server.use(
      http.get('/api/v1/roles/r1', () => HttpResponse.json({ ...role, name }, { headers: { ETag: etag } })),
      http.put('/api/v1/roles/r1', async ({ request }) => {
        sent.push(await request.json(), request.headers.get('If-Match'))
        return sent.at(-1) === etag ? HttpResponse.json(role, { headers: { ETag: '"3"' } }) : HttpResponse.json({}, { status: 412 })
      }),
    )
    renderForm()
    const field = await screen.findByRole('textbox', { name: 'Name' })
    ;[name, etag] = ['Helpdesk', '"2"'] // someone else renames it

    await user.type(field, ' team')
    await user.click(screen.getByRole('button', { name: 'Save' }))
    expect(await screen.findByRole('alert')).toHaveTextContent('Someone else changed this')
    expect(field).toHaveValue('Support team')
    await user.click(screen.getByRole('button', { name: 'Reload' }))
    await vi.waitFor(() => expect(screen.getByRole('textbox', { name: 'Name' })).toHaveValue('Helpdesk'))
    await user.type(screen.getByRole('textbox', { name: 'Name' }), ' team')
    await user.click(screen.getByRole('button', { name: 'Save' }))

    await vi.waitFor(() => expect(window.location.pathname).toBe('/roles/r1'))
    expect(sent).toEqual([{ name: 'Support team' }, '"1"', { name: 'Helpdesk team' }, '"2"'])
  })

  it('shows which permissions of the role the user is missing', async () => {
    const user = userEvent.setup()
    server.use(
      http.get('/api/v1/roles/r1', () => HttpResponse.json(role, { headers: { ETag: '"1"' } })),
      http.put('/api/v1/roles/r1', () => HttpResponse.json({ detail: 'Only users who have all permissions of a role can rename it, missing: people.read' }, { status: 403 })),
    )
    renderForm()

    await user.type(await screen.findByRole('textbox', { name: 'Name' }), ' team')
    await user.click(screen.getByRole('button', { name: 'Save' }))

    expect(await screen.findByRole('alert')).toHaveTextContent('missing: people.read')
    expect(screen.queryByRole('button', { name: /Reload|Try again/ })).not.toBeInTheDocument()
    expect(window.location.pathname).toBe('/roles/r1/edit')
  })

  it('says that a name has a hidden character, without sending it', async () => {
    const user = userEvent.setup()
    server.use(http.get('/api/v1/roles/r1', () => HttpResponse.json(role, { headers: { ETag: '"1"' } }))) // a put would fail the test
    renderForm()
    const field = await screen.findByRole('textbox', { name: 'Name' })

    await user.type(field, '\u200B')
    await user.click(screen.getByRole('button', { name: 'Save' }))

    expect(field).toHaveAccessibleDescription('Name has a hidden character, probably copied with the text. Type it again')
  })
})
