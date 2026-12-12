import { screen } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import { http, HttpResponse } from 'msw'
import { describe, expect, it } from 'vitest'
import { renderPage } from '../test/renderPage'
import { server } from '../test/server'
import { Users } from './Users'

describe('Users', () => {
  it('shows the users', async () => {
    const items = [
      { createdOn: '2026-01-15T12:00:00Z', displayName: 'Ada Lovelace', id: '1', isActive: true, personId: '11', username: 'ada.lovelace' },
      { createdOn: '2025-01-15T12:00:00Z', id: '2', isActive: false, personId: '12', username: 'grace.hopper' }, // no display name
    ]
    server.use(http.get('/api/v1/users', () => HttpResponse.json({ items, startIndex: 0, totalCount: 2 })))

    renderPage(<Users />)

    expect(await screen.findByRole('row', { name: /^ada.lovelace Ada Lovelace Yes .*2026/ })).toBeInTheDocument()
    expect(screen.getByRole('row', { name: /^grace.hopper No .*2025/ })).toBeInTheDocument()
    expect(screen.getByText('1-2 of 2')).toBeInTheDocument()
    expect(screen.getByRole('columnheader', { name: 'Name' })).toBeInTheDocument()
    expect(screen.queryByRole('button', { name: 'Name' })).not.toBeInTheDocument() // the api can't sort by it
  })

  it('sorts by the columns in the order they were clicked, most recent first', async () => {
    const user = userEvent.setup()
    server.use(
      http.get('/api/v1/users', ({ request }) => {
        const query = new URL(request.url).searchParams
        const username = `${query.getAll('OrderBy').join()} ${query.getAll('Asc').join()}` // shows what was requested
        return HttpResponse.json({ items: [{ createdOn: '2026-01-15T12:00:00Z', id: '1', isActive: true, personId: '11', username }], startIndex: 0, totalCount: 1 })
      }),
    )
    renderPage(<Users />)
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

  it('goes back to the first page when the order changes', async () => {
    const user = userEvent.setup()
    server.use(
      http.get('/api/v1/users', ({ request }) => {
        const startIndex = Number(new URL(request.url).searchParams.get('StartIndex'))
        return HttpResponse.json({ items: [{ createdOn: '2026-01-15T12:00:00Z', id: '1', isActive: true, personId: '11', username: 'ada.lovelace' }], startIndex, totalCount: 6 })
      }),
    )
    renderPage(<Users />)
    await user.click(await screen.findByRole('button', { name: 'Next' }))
    expect(await screen.findByText('6-6 of 6')).toBeInTheDocument()

    await user.click(screen.getByRole('button', { name: 'Created' }))

    expect(await screen.findByText('1-1 of 6')).toBeInTheDocument()
  })
})
