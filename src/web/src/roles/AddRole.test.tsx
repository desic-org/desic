import { screen, within } from '@testing-library/react'
import userEvent, { type UserEvent } from '@testing-library/user-event'
import { http, HttpResponse } from 'msw'
import { Route, Routes } from 'react-router'
import { describe, expect, it, vi } from 'vitest'
import App from '../app/App'
import { createdAndModified, userWithPermission } from '../test/data'
import { renderPage } from '../test/renderPage'
import { server } from '../test/server'
import { AddRole } from './AddRole'

function renderForm() {
  renderPage(
    <Routes>
      <Route path="/roles/new" element={<AddRole />} />
    </Routes>,
    '/roles/new',
  )
}

describe('AddRole', () => {
  it('sends the name and opens the new role, once even when clicked fast', async () => {
    const user = userEvent.setup()
    const bodies: unknown[] = []
    let answer = () => {}
    const waiting = new Promise<void>((resolve) => (answer = resolve))
    server.use(
      http.post('/api/v1/roles', async ({ request }) => {
        bodies.push(await request.json())
        await waiting
        return HttpResponse.json({ id: 'r7' }, { status: 201 })
      }),
    )
    renderForm()

    await user.type(screen.getByRole('textbox', { name: 'Name' }), ' Support ')
    await user.dblClick(screen.getByRole('button', { name: 'Save' }))
    expect(screen.getByRole('button', { name: 'Save' })).toBeDisabled()
    expect(screen.getByRole('button', { name: 'Cancel' })).toBeDisabled()
    answer()

    await vi.waitFor(() => expect(window.location.pathname).toBe('/roles/r7'))
    expect(bodies).toEqual([{ name: 'Support', permissions: [] }])
  })

  it('goes back to the list when it is cancelled', async () => {
    const user = userEvent.setup()
    renderForm()

    await user.click(screen.getByRole('button', { name: 'Cancel' }))

    expect(window.location.pathname).toBe('/roles')
  })

  it.each([
    [409, { detail: "A role with name 'Support' already exists" }, "A role with name 'Support' already exists"],
    [400, { errors: { Name: ["'Name' is not in the correct format."] } }, "'Name' is not in the correct format."],
  ])('shows a %i of the api at the field, and continues there', async (status, problem, message) => {
    const user = userEvent.setup()
    server.use(http.post('/api/v1/roles', () => HttpResponse.json(problem, { status })))
    renderForm()
    const name = screen.getByRole('textbox', { name: 'Name' })

    await user.type(name, 'Support')
    await user.click(screen.getByRole('button', { name: 'Save' }))

    await vi.waitFor(() => expect(name).toHaveFocus())
    expect(name).toHaveAccessibleDescription(message)
    expect(screen.getAllByRole('alert')).toHaveLength(1)
    expect(name).toHaveValue('Support')
    expect(window.location.pathname).toBe('/roles/new')
  })

  it('shows any other error below the buttons until the form refuses a later Save, and continues at Save', async () => {
    const user = userEvent.setup()
    server.use(http.post('/api/v1/roles', () => HttpResponse.json({ title: 'Something went wrong' }, { status: 500 })))
    renderForm()
    const name = screen.getByRole('textbox', { name: 'Name' })

    await user.type(name, 'Support')
    await user.click(screen.getByRole('button', { name: 'Save' }))
    expect(await screen.findByRole('alert')).toHaveTextContent('Something went wrong')
    expect(screen.getByRole('button', { name: 'Save' })).toHaveFocus()

    await user.clear(name)
    await user.click(screen.getByRole('button', { name: 'Save' }))
    expect(screen.getByRole('alert')).toHaveTextContent('Enter a name')
  })

  it('says that a name has a hidden character, without sending it', async () => {
    const user = userEvent.setup()
    renderForm() // a request would fail the test
    const name = screen.getByRole('textbox', { name: 'Name' })

    await user.type(name, 'Support\u200B')
    await user.click(screen.getByRole('button', { name: 'Save' }))

    expect(name).toHaveAccessibleDescription('Name has a hidden character, probably copied with the text. Type it again')
    expect(name).toHaveFocus()
  })

  const leaveText = "You have changes that aren't saved. Leave this page?"

  // from the list, as a user does
  async function openForm(user: UserEvent) {
    server.use(
      http.get('/api/v1/roles', () => HttpResponse.json({ items: [], startIndex: 0, totalCount: 0 })),
      http.get('/api/v1/roles/r7', () => HttpResponse.json({ ...createdAndModified('2026-01-01T10:00:00Z'), id: 'r7', isSystem: false, name: 'Support', permissions: ['people.read', 'users.read'] })),
      http.get('/api/v1/me', () => HttpResponse.json({ ...userWithPermission, permissions: ['roles.manage', 'roles.read'] })),
      http.get('/api/v1/permissions', () => HttpResponse.json({ items: ['people.read', 'users.read', 'users.update'].map((key) => ({ description: `About ${key}`, key })) })),
    )
    renderPage(<App />, '/roles')
    await user.click(await screen.findByRole('link', { name: 'Add' }))
  }

  async function mark(user: UserEvent, permission: string) {
    if (!screen.queryByRole('combobox')) await user.click(screen.getByRole('button', { name: 'Add permission' }))
    await user.click(screen.getByRole('combobox', { name: 'Permission' }))
    await user.click(await screen.findByRole('option', { name: new RegExp(`^${permission}`) }))
  }

  it('saves the name and the permissions in one request, and does not ask before it opens the new role', async () => {
    const user = userEvent.setup()
    const bodies: unknown[] = []
    server.use(http.post('/api/v1/roles', async ({ request }) => { bodies.push(await request.json()); return HttpResponse.json({ id: 'r7' }, { status: 201 }) }))
    await openForm(user)
    expect(screen.getByText('None')).toBeInTheDocument()
    await user.type(screen.getByRole('textbox', { name: 'Name' }), 'Support')

    await mark(user, 'users.update')
    await mark(user, 'people.read')
    await mark(user, 'users.read')
    expect(screen.getByRole('status')).toHaveTextContent('3 permissions to add')
    await user.click(screen.getByRole('button', { name: 'Undo permission users.update' }))
    expect(screen.getByRole('heading', { name: 'Permissions' })).toHaveFocus()
    expect(screen.getAllByRole('row').map((x) => x.textContent)).toEqual(['PermissionChange', 'people.readUndoWill be added', 'users.readUndoWill be added'])
    expect(bodies).toEqual([]) // no button of the permissions saves the form
    await user.click(screen.getByRole('button', { name: 'Save' }))

    expect(await screen.findByRole('heading', { name: 'Support', level: 1 })).toBeInTheDocument()
    expect(bodies).toEqual([{ name: 'Support', permissions: ['people.read', 'users.read'] }])
    expect(screen.queryByText(leaveText)).not.toBeInTheDocument()
  })

  it('does not save the form with Enter in the field to choose a permission', async () => {
    const user = userEvent.setup()
    const bodies: unknown[] = []
    server.use(http.post('/api/v1/roles', async ({ request }) => { bodies.push(await request.json()); return HttpResponse.json({ id: 'r7' }, { status: 201 }) }))
    await openForm(user)
    await user.type(screen.getByRole('textbox', { name: 'Name' }), 'Support')
    await user.click(screen.getByRole('button', { name: 'Add permission' }))
    await screen.findByRole('combobox', { name: 'Permission' })

    await user.keyboard('people.read')
    await screen.findByRole('option', { name: /^people.read/ })
    await user.keyboard('{Enter}')
    expect(screen.getByRole('status')).toHaveTextContent('1 permission to add')
    expect(screen.getByRole('combobox', { name: 'Permission' })).toHaveFocus()
    await user.keyboard('{Enter}')

    expect(screen.getByRole('button', { name: 'Save' })).toBeEnabled()
    expect(bodies).toEqual([])
    await user.click(screen.getByRole('textbox', { name: 'Name' }))
    await user.keyboard('{Enter}') // still saves in the other fields
    await vi.waitFor(() => expect(bodies).toEqual([{ name: 'Support', permissions: ['people.read'] }]))
  })

  it('keeps the permissions when the api refuses one, and says why', async () => {
    const user = userEvent.setup()
    server.use(http.post('/api/v1/roles', () => HttpResponse.json({ detail: 'missing: users.update' }, { status: 403 })))
    await openForm(user)
    await mark(user, 'users.update')
    await user.type(screen.getByRole('textbox', { name: 'Name' }), 'Support')
    await user.click(screen.getByRole('button', { name: 'Save' }))

    expect(await screen.findByRole('alert')).toHaveTextContent('missing: users.update')
    expect(screen.getByRole('button', { name: 'Undo permission users.update' })).toBeEnabled()
  })

  it('can not change the permissions while it is saving', async () => {
    const user = userEvent.setup()
    let answer = () => {}
    const waiting = new Promise<void>((resolve) => (answer = resolve))
    server.use(http.post('/api/v1/roles', async () => { await waiting; return HttpResponse.json({ id: 'r7' }, { status: 201 }) }))
    await openForm(user)
    await mark(user, 'users.update')
    await user.type(screen.getByRole('textbox', { name: 'Name' }), 'Support')
    await user.click(screen.getByRole('button', { name: 'Save' }))

    expect(within(screen.getByRole('form', { name: 'Add role' })).getAllByRole('button').filter((x) => !x.matches(':disabled'))).toEqual([])
    expect(screen.getByRole('combobox', { name: 'Permission' })).toBeDisabled()
    answer()
    expect(await screen.findByRole('heading', { name: 'Support', level: 1 })).toBeInTheDocument()
  })

  it.each(['a name', 'a permission'])('asks before it is left with %s, except with "Cancel"', async (what) => {
    const user = userEvent.setup()
    await openForm(user)
    if (what === 'a name') await user.type(screen.getByRole('textbox', { name: 'Name' }), 'S')
    else await mark(user, 'users.update')

    await user.click(within(screen.getByRole('navigation', { name: 'Breadcrumb' })).getByRole('link', { name: 'Roles' }))
    const question = screen.getByText(leaveText)
    expect(question).toHaveFocus()
    expect(question.compareDocumentPosition(screen.getByRole('button', { name: 'Save' })) & Node.DOCUMENT_POSITION_FOLLOWING).toBeTruthy() // above the buttons
    await user.click(screen.getByRole('button', { name: 'Stay' }))
    expect(window.location.pathname).toBe('/roles/new')
    await user.click(screen.getByRole('button', { name: 'Cancel' }))
    await vi.waitFor(() => expect(window.location.pathname).toBe('/roles'))
    expect(screen.queryByText(leaveText)).not.toBeInTheDocument()
  })

  it('does not ask when nothing was entered, or when it is empty again', async () => {
    const user = userEvent.setup()
    await openForm(user)
    await user.type(screen.getByRole('textbox', { name: 'Name' }), 'S{Backspace}')
    await user.click(within(screen.getByRole('navigation', { name: 'Breadcrumb' })).getByRole('link', { name: 'Roles' }))
    expect(window.location.pathname).toBe('/roles')
  })
})
