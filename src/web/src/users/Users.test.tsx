import { screen, within } from '@testing-library/react'
import userEvent, { type UserEvent } from '@testing-library/user-event'
import { http, HttpResponse } from 'msw'
import { describe, expect, it, vi } from 'vitest'
import { createDateFormats, DateFormats } from '../shared/dates/dateFormats'
import { createdAndModified, pageProps } from '../test/data'
import { go, renderPage } from '../test/renderPage'
import { server } from '../test/server'
import { Users } from './Users'

const [supportId, editorsId] = ['019b0000-0000-7000-8000-000000000001', '019b0000-0000-7000-8000-000000000002']
const roles = [{ id: editorsId, name: 'Editors' }, { id: supportId, name: 'R&D support' }]
const roleHandlers = [
  http.get('/api/v1/roles', () => HttpResponse.json({ items: roles, startIndex: 0, totalCount: 2 })),
  http.get('/api/v1/roles/:id', ({ params }) => HttpResponse.json(roles.find((role) => role.id === params.id))),
]
async function chooseRole(user: UserEvent, name: string) {
  await user.click(screen.getByRole('combobox', { name: 'Role' }))
  await user.click(await screen.findByRole('option', { name }))
}

const typeDay = (user: UserEvent, label: string) => user.type(screen.getByLabelText(label), '2026-12-09')

describe('Users', () => {
  it('shows the users', async () => {
    const items = [
      { ...createdAndModified('2026-01-15T12:00:00Z', '2027-03-15T12:00:00Z'), displayName: 'Ada Lovelace', id: '1', isActive: true, personId: '11', username: 'ada.lovelace' },
      { ...createdAndModified('2025-01-15T12:00:00Z'), id: '2', isActive: false, personId: '12', username: 'grace.hopper' }, // no display name
    ]
    server.use(http.get('/api/v1/users', () => HttpResponse.json({ items, startIndex: 0, totalCount: 2 })))

    renderPage(<Users {...pageProps()} />)

    expect(await screen.findByRole('row', { name: /^ada.lovelace Ada Lovelace Yes .*2026.*2027/ })).toBeInTheDocument()
    expect(screen.getByRole('row', { name: /^grace.hopper No .*2025/ })).toBeInTheDocument()
    expect(screen.getByText('1-2 of 2')).toBeInTheDocument()
    expect(screen.getByRole('columnheader', { name: 'Name' })).toBeInTheDocument()
    expect(screen.queryByRole('button', { name: 'Name' })).not.toBeInTheDocument() // the api can't sort by it
  })

  it('has nothing for deleted users for someone who may only see deleted people', async () => {
    server.use(http.get('/api/v1/users', ({ request }) => HttpResponse.json({ items: [{ ...createdAndModified('2026-01-15T12:00:00Z'), id: '1', isActive: true, personId: '11', username: new URL(request.url).searchParams.get('Deleted') ?? 'not asked' }], startIndex: 0, totalCount: 1 })))

    renderPage(<Users {...pageProps(['people.read-deleted'])} />, '/users?deleted=Only')

    expect(await screen.findByRole('link', { name: 'not asked' })).toBeInTheDocument()
    expect(screen.queryByRole('list', { name: 'Active filters' })).not.toBeInTheDocument()
  })

  it('only loses the order by "Deleted" when the filter is removed', async () => {
    const user = userEvent.setup()
    server.use(http.get('/api/v1/users', () => HttpResponse.json({ items: [], startIndex: 0, totalCount: 0 })))
    renderPage(<Users {...pageProps(['users.read-deleted'])} />, '/users?deleted=Only&sort=-DeletedOn,-CreatedOn')

    await user.click(await screen.findByRole('button', { name: 'Remove filter Deleted: Only' }))

    expect(window.location.search).toBe('?sort=-CreatedOn')
  })

  it('sorts by the columns in the order they were clicked, most recent first', async () => {
    const user = userEvent.setup()
    server.use(
      http.get('/api/v1/users', ({ request }) => {
        const query = new URL(request.url).searchParams
        const username = `${query.getAll('OrderBy').join()} ${query.getAll('Asc').join()}` // shows what was requested
        return HttpResponse.json({ items: [{ ...createdAndModified('2026-01-15T12:00:00Z'), id: '1', isActive: true, personId: '11', username }], startIndex: 0, totalCount: 1 })
      }),
    )
    renderPage(<Users {...pageProps()} />)
    expect(await screen.findByRole('cell', { name: 'Username true' })).toBeInTheDocument()

    await user.click(screen.getByRole('button', { name: 'Active' }))
    expect(await screen.findByRole('cell', { name: 'IsActive,Username true,true' })).toBeInTheDocument()

    // the first column changes direction
    await user.click(screen.getByRole('button', { name: 'Active' }))
    expect(await screen.findByRole('cell', { name: 'IsActive,Username false,true' })).toBeInTheDocument()

    await user.click(screen.getByRole('button', { name: 'Created' }))
    expect(await screen.findByRole('cell', { name: 'CreatedOn,IsActive,Username true,false,true' })).toBeInTheDocument()

    // another column becomes the first one and keeps its direction
    await user.click(screen.getByRole('button', { name: 'Active' }))
    expect(await screen.findByRole('cell', { name: 'IsActive,CreatedOn,Username false,true,true' })).toBeInTheDocument()

    expect(screen.getByRole('table', { name: 'Sorted by Active (descending), then Created (ascending), then Username (ascending)' })).toBeInTheDocument()
    expect(screen.getByRole('columnheader', { name: 'Active' })).toHaveAttribute('aria-sort', 'descending')
    expect(screen.getByRole('columnheader', { name: 'Created' })).not.toHaveAttribute('aria-sort') // only allowed for one column
  })

  it('sorts with "Sort by" the first column, and keeps the earlier ones like the headers', async () => {
    const user = userEvent.setup()
    server.use(
      http.get('/api/v1/users', ({ request }) => {
        const query = new URL(request.url).searchParams
        const username = `${query.getAll('OrderBy').join()} ${query.getAll('Asc').join()}`
        return HttpResponse.json({ items: [{ ...createdAndModified('2026-01-15T12:00:00Z'), id: '1', isActive: true, personId: '11', username }], startIndex: 0, totalCount: 1 })
      }),
    )
    renderPage(<Users {...pageProps()} />)
    expect(await screen.findByRole('cell', { name: 'Username true' })).toBeInTheDocument()
    expect(within(screen.getByRole('combobox', { name: 'Sort by' })).getAllByRole('option').map((option) => option.textContent)).toEqual(['Username', 'Active', 'Created', 'Modified']) // not Name: the api can't sort by it

    await user.selectOptions(screen.getByRole('combobox', { name: 'Sort by' }), 'Active')
    expect(await screen.findByRole('cell', { name: 'IsActive,Username true,true' })).toBeInTheDocument()

    await user.selectOptions(screen.getByRole('combobox', { name: 'Sort by' }), 'Modified')
    expect(await screen.findByRole('cell', { name: 'ModifiedOn,IsActive,Username true,true,true' })).toBeInTheDocument()

    // the button changes the direction of the first one
    await user.click(screen.getByRole('button', { name: 'Ascending, change to descending' }))
    expect(await screen.findByRole('cell', { name: 'ModifiedOn,IsActive,Username false,true,true' })).toBeInTheDocument()
    expect(screen.getByRole('button', { name: 'Descending, change to ascending' })).toBeInTheDocument()
    expect(screen.getByRole('combobox', { name: 'Sort by' })).toHaveValue('ModifiedOn')
  })

  it('goes back to the first page when the order changes', async () => {
    const user = userEvent.setup()
    server.use(
      http.get('/api/v1/users', ({ request }) => {
        const startIndex = Number(new URL(request.url).searchParams.get('StartIndex'))
        return HttpResponse.json({ items: [{ ...createdAndModified('2026-01-15T12:00:00Z'), id: '1', isActive: true, personId: '11', username: 'ada.lovelace' }], startIndex, totalCount: 11 })
      }),
    )
    renderPage(<Users {...pageProps()} />)
    await user.click(await screen.findByRole('button', { name: 'Next' }))
    expect(await screen.findByText('11-11 of 11')).toBeInTheDocument()

    await user.click(screen.getByRole('button', { name: 'Created' }))

    expect(await screen.findByText('1-1 of 11')).toBeInTheDocument()
  })

  it.each<[string, (user: UserEvent) => Promise<void>, string, string]>([
    ['Username contains', (user: UserEvent) => user.type(screen.getByRole('searchbox', { name: 'Username contains' }), 'ada'), 'UsernameContains=ada', 'Username contains: ada'],
    ['Role', (user: UserEvent) => chooseRole(user, 'R&D support'), `RoleId=${supportId}`, 'Role: R&D support'],
    ['Active', (user: UserEvent) => user.selectOptions(screen.getByRole('combobox', { name: 'Active' }), 'No'), 'IsActive=false', 'Active: No'],
    ['Deleted', (user: UserEvent) => user.selectOptions(screen.getByRole('combobox', { name: 'Deleted' }), 'Included'), 'Deleted=Include', 'Deleted: Included'],
    ['Created from', (user) => typeDay(user, 'Created from'), 'CreatedOnMin', 'Created from: 12/09/2026'],
    ['Created until', (user) => typeDay(user, 'Created until'), 'CreatedOnMax', 'Created until: 12/09/2026'],
    ['Modified from', (user) => typeDay(user, 'Modified from'), 'ModifiedOnMin', 'Modified from: 12/09/2026'],
    ['Modified until', (user) => typeDay(user, 'Modified until'), 'ModifiedOnMax', 'Modified until: 12/09/2026'],
    ['Deleted from', (user) => typeDay(user, 'Deleted from'), 'Deleted=Only,DeletedOnMin', 'Deleted from: 12/09/2026'],
    ['Deleted until', (user) => typeDay(user, 'Deleted until'), 'Deleted=Only,DeletedOnMax', 'Deleted until: 12/09/2026'],
  ])('filters by %s, keeps the order of several columns, and starts at the first page', async (label, enter, parameter, badge) => {
    const user = userEvent.setup()
    server.use(
      ...roleHandlers,
      http.get('/api/v1/users', ({ request }) => {
        const query = new URL(request.url).searchParams
        const filters = [...query].filter(([name]) => /^(UsernameContains|IsActive|Role|RoleId|Deleted|(Created|Modified|Deleted)On(Min|Max))$/.test(name)).map(([name, value]) => (name.includes('On') ? name : `${name}=${value}`)) // the moment depends on the time zone of the computer
        const username = `${query.getAll('OrderBy').join()} ${query.getAll('Asc').join()} from ${query.get('StartIndex')} ${filters.join()}`
        return HttpResponse.json({ items: [{ ...createdAndModified('2026-01-15T12:00:00Z'), id: '1', isActive: true, personId: '11', username }], startIndex: 0, totalCount: 30 })
      }),
    )
    renderPage(<DateFormats value={createDateFormats({ locale: 'en-US' })}><Users {...pageProps(['users.read-deleted', 'users.read-access', 'roles.read'])} /></DateFormats>, '/users?sort=-IsActive,CreatedOn&page=2')
    expect(await screen.findByRole('cell', { name: 'IsActive,CreatedOn false,true from 10' })).toBeInTheDocument()

    await user.click(screen.getByRole('button', { name: 'Filter' }))
    await user.selectOptions(screen.getByRole('combobox', { name: 'Filter by' }), label)
    await enter(user)
    await user.click(screen.getByRole('button', { name: 'Apply' }))

    expect(await screen.findByRole('cell', { name: `IsActive,CreatedOn false,true from 0 ${parameter}` })).toBeInTheDocument()
    expect(await screen.findByText(badge)).toBeInTheDocument()
  })

  it('shows the users and the name of the previous role again after going back from another one', async () => {
    const user = userEvent.setup()
    server.use(
      ...roleHandlers,
      http.get('/api/v1/users', ({ request }) => {
        const username = `has ${new URL(request.url).searchParams.get('RoleId')}`
        return HttpResponse.json({ items: [{ ...createdAndModified('2026-01-15T12:00:00Z'), id: '1', isActive: true, personId: '11', username }], startIndex: 0, totalCount: 1 })
      }),
    )
    renderPage(<Users {...pageProps(['users.read-access', 'roles.read'])} />, `/users?roleId=${supportId}`)
    expect(await screen.findByRole('cell', { name: `has ${supportId}` })).toBeInTheDocument()
    expect(await screen.findByText('Role: R&D support')).toBeInTheDocument()

    await user.click(screen.getByRole('button', { name: 'Filter, 1 active' }))
    await vi.waitFor(() => expect(screen.getByRole('combobox', { name: 'Role' })).toHaveValue('R&D support'))
    await chooseRole(user, 'Editors')
    await user.click(screen.getByRole('button', { name: 'Apply' }))
    expect(await screen.findByRole('cell', { name: `has ${editorsId}` })).toBeInTheDocument()
    expect(await screen.findByText('Role: Editors')).toBeInTheDocument()

    await go('back')
    expect(screen.queryByText('Role: Editors')).not.toBeInTheDocument() // not for a moment either
    expect(await screen.findByText('Role: R&D support')).toBeInTheDocument()
    expect(await screen.findByRole('cell', { name: `has ${supportId}` })).toBeInTheDocument()
  })

  // without users.read-access the api would refuse it, and then the whole list is an error; without roles.read there is no name for it
  it.each([
    ['users.read-access', ['users.read-deleted', 'roles.read', 'users.manage-access']],
    ['roles.read', ['users.read-deleted', 'users.read-access', 'users.manage-access']],
  ])('ignores a role in the address without %s', async (_, permissions) => {
    const user = userEvent.setup()
    const asked: string[] = []
    server.use(
      http.get('/api/v1/users', ({ request }) => {
        asked.push(new URL(request.url).search)
        return HttpResponse.json({ items: [], startIndex: 0, totalCount: 0 })
      }),
    )
    renderPage(<Users {...pageProps(permissions)} />, `/users?roleId=${supportId}`)

    await user.click(await screen.findByRole('button', { name: 'Filter' }))
    expect(within(screen.getByRole('combobox', { name: 'Filter by' })).queryByRole('option', { name: 'Role' })).not.toBeInTheDocument()
    expect(asked).toHaveLength(1)
    expect(asked[0]).not.toContain('Role')
    expect(screen.queryByRole('list', { name: 'Active filters' })).not.toBeInTheDocument()
  })

  it('keeps the order of several columns in the address, and shows the previous order again when going back', async () => {
    const user = userEvent.setup()
    server.use(
      http.get('/api/v1/users', ({ request }) => {
        const query = new URL(request.url).searchParams
        const username = `${query.getAll('OrderBy').join()} ${query.getAll('Asc').join()} from ${query.get('StartIndex')}`
        return HttpResponse.json({ items: [{ ...createdAndModified('2026-01-15T12:00:00Z'), id: '1', isActive: true, personId: '11', username }], startIndex: 0, totalCount: 30 })
      }),
    )
    renderPage(<Users {...pageProps()} />, '/users?sort=-IsActive,CreatedOn&page=2')
    expect(await screen.findByRole('cell', { name: 'IsActive,CreatedOn false,true from 10' })).toBeInTheDocument()

    await user.click(screen.getByRole('button', { name: 'Username' }))

    expect(await screen.findByRole('cell', { name: 'Username,IsActive,CreatedOn true,false,true from 0' })).toBeInTheDocument()
    expect(window.location.search).toBe('?sort=Username%2C-IsActive%2CCreatedOn')

    await go('back')

    expect(await screen.findByRole('cell', { name: 'IsActive,CreatedOn false,true from 10' })).toBeInTheDocument()
  })
})
