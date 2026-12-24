import { screen } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import { http, HttpResponse } from 'msw'
import { Route, Routes } from 'react-router'
import { describe, expect, it, vi } from 'vitest'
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
    expect(bodies).toEqual([{ name: 'Support' }])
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
})
