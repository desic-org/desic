import { screen, within } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import { http, HttpResponse } from 'msw'
import { Route, Routes } from 'react-router'
import { describe, expect, it, vi } from 'vitest'
import { createdAndModified, deleted, pageProps } from '../test/data'
import { renderPage } from '../test/renderPage'
import { server } from '../test/server'
import { RoleDetails } from './RoleDetails'

const role = { ...createdAndModified('2026-01-01T10:00:00Z'), id: 'r1', isSystem: false, name: 'Support', permissions: ['people.read', 'users.read'] }

function load(values: object = {}) {
  server.use(http.get('/api/v1/roles/r1', () => HttpResponse.json({ ...role, ...values }, { headers: { ETag: '"1"' } })))
}

function renderDetails(permissions = ['roles.manage', 'roles.read-deleted']) {
  renderPage(
    <Routes>
      <Route path="/roles/:id" element={<RoleDetails {...pageProps(permissions)} />} />
    </Routes>,
    '/roles/r1',
  )
}

// everything that changes the role; "Copy id" doesn't
const changeButtons = () => screen.queryAllByRole('button').map((x) => x.textContent || x.title).filter((x) => x !== 'Copy id')

describe('RoleDetails', () => {
  it('shows the values and the permissions of a role', async () => {
    load()

    renderDetails()

    expect(await screen.findByRole('heading', { name: 'Support', level: 1 })).toBeInTheDocument()
    expect(screen.getAllByRole('term').map((x) => x.textContent)).toEqual(['Name', 'Created', 'Modified', 'Id'])
    expect(within(screen.getByRole('table', { name: 'Permissions' })).getAllByRole('row').map((x) => x.textContent)).toEqual(['Permission', 'people.read', 'users.read'])
    expect(within(screen.getByRole('navigation', { name: 'Breadcrumb' })).getByRole('link', { name: 'Roles' })).toHaveAttribute('href', '/roles')
    expect(changeButtons()).toEqual(['Delete role'])
    expect(screen.queryByText(/every permission/)).not.toBeInTheDocument()
  })

  it('says that a role has no permissions', async () => {
    load({ permissions: [] })

    renderDetails()

    expect(await screen.findByText('None')).toBeInTheDocument()
    expect(screen.queryByRole('table')).not.toBeInTheDocument()
  })

  it('shows why a role that someone has can not be deleted, and lets the user try again', async () => {
    const user = userEvent.setup()
    load()
    server.use(
      http.delete('/api/v1/roles/r1', () => {
        ;(document.activeElement as HTMLElement).blur() // as a browser does when a button that has the focus is disabled, but jsdom doesn't
        return HttpResponse.json({ detail: "The role 'Support' can't be deleted because there are users who have it" }, { status: 409 })
      }),
    )
    renderDetails()

    await user.click(await screen.findByRole('button', { name: 'Delete role' }))
    expect(screen.getByText('Delete the role Support?')).toHaveFocus()
    expect(changeButtons()).toEqual(['Delete', 'Cancel'])
    await user.click(screen.getByRole('button', { name: 'Delete' }))

    expect(await screen.findByRole('alert')).toHaveTextContent("The role 'Support' can't be deleted because there are users who have it")
    await vi.waitFor(() => expect(screen.getByRole('button', { name: 'Delete' })).toHaveFocus())
    await user.click(screen.getByRole('button', { name: 'Cancel' }))
    expect(screen.getByRole('button', { name: 'Delete role' })).toHaveFocus()
    expect(window.location.pathname).toBe('/roles/r1')
  })

  it('goes to the list after deleting the role', async () => {
    const user = userEvent.setup()
    load()
    server.use(http.delete('/api/v1/roles/r1', () => new HttpResponse(null, { status: 204 })))
    renderDetails()

    await user.click(await screen.findByRole('button', { name: 'Delete role' }))
    await user.click(screen.getByRole('button', { name: 'Delete' }))

    await vi.waitFor(() => expect(window.location.pathname).toBe('/roles'))
  })

  it('says that a system role can not be changed, and has no button for it', async () => {
    load({ isSystem: true })

    renderDetails()

    expect(await screen.findByText("This role has every permission, and can't be changed or deleted.")).toBeInTheDocument()
    expect(screen.getByRole('table', { name: 'Permissions' })).toBeInTheDocument()
    expect(changeButtons()).toEqual([])
  })

  it('shows a deleted role with the permissions that it had, without a button to change it', async () => {
    server.use(http.get('/api/v1/roles/r1', ({ request }) => (new URL(request.url).searchParams.get('Deleted') === 'Only' ? HttpResponse.json({ ...role, deleted }) : HttpResponse.json({}, { status: 404 }))))

    renderDetails()

    expect(await screen.findByText(/^Deleted on/)).toBeInTheDocument()
    expect(screen.getByRole('row', { name: 'people.read' })).toBeInTheDocument()
    expect(changeButtons()).toEqual([])
  })

  it('does not ask for a deleted role with only the permission for other deleted items', async () => {
    const asked: string[] = []
    server.use(http.get('/api/v1/roles/r1', ({ request }) => { asked.push(new URL(request.url).search); return HttpResponse.json({ detail: 'Not found' }, { status: 404 }) }))

    renderDetails(['users.read-deleted', 'people.read-deleted'])

    expect(await screen.findByRole('alert')).toHaveTextContent('Not found')
    expect(asked).toEqual([''])
  })

  it('has no button to change it without the permission to manage roles', async () => {
    load()

    renderDetails(['users.delete', 'people.delete'])

    expect(await screen.findByRole('heading', { name: 'Support' })).toBeInTheDocument()
    expect(changeButtons()).toEqual([])
  })
})
