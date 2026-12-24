import { screen } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import { http, HttpResponse } from 'msw'
import { describe, expect, it } from 'vitest'
import { createdAndModified, pageProps } from '../test/data'
import { renderPage } from '../test/renderPage'
import { server } from '../test/server'
import { Roles } from './Roles'

// answers with a role whose name is the query that was sent, without the parameters that every list sends
function showRequests() {
  server.use(
    http.get('/api/v1/roles', ({ request }) => {
      const query = [...new URL(request.url).searchParams].filter(([name]) => !['Asc', 'Count', 'IncludeTotalCount', 'StartIndex'].includes(name))
      const name = query.map((x) => x.join('=')).join('&')
      return HttpResponse.json({ items: [{ ...createdAndModified('2026-01-15T12:00:00Z', '2027-03-15T12:00:00Z'), id: 'r1', name }], startIndex: 0, totalCount: 1 })
    }),
  )
}

describe('Roles', () => {
  it('shows the roles by name, each with a link to its page', async () => {
    showRequests()

    renderPage(<Roles {...pageProps()} />)

    expect(await screen.findByRole('row', { name: /^OrderBy=Name .*2026.*2027/ })).toBeInTheDocument()
    expect(screen.getByRole('link', { name: 'OrderBy=Name' })).toHaveAttribute('href', '/roles/r1')
  })

  it('filters by a part of the name', async () => {
    const user = userEvent.setup()
    showRequests()
    renderPage(<Roles {...pageProps()} />)

    await user.click(await screen.findByRole('button', { name: 'Filter' }))
    await user.type(screen.getByRole('searchbox', { name: 'Name contains' }), 'supp{Enter}')

    expect(await screen.findByRole('link', { name: 'OrderBy=Name&NameContains=supp' })).toBeInTheDocument()
  })

  it('offers to add a role only with the permission to manage roles', async () => {
    showRequests()
    const { unmount } = renderPage(<Roles {...pageProps(['users.create', 'people.create'])} />)
    await screen.findByRole('table')
    expect(screen.queryByRole('link', { name: 'Add' })).not.toBeInTheDocument()
    unmount()

    renderPage(<Roles {...pageProps(['roles.manage'])} />)

    expect(await screen.findByRole('link', { name: 'Add' })).toHaveAttribute('href', '/roles/new')
  })

  it.each([
    [['users.read-deleted', 'people.read-deleted'], 'OrderBy=Name'], // of other entity types
    [['roles.read-deleted'], 'OrderBy=Name&Deleted=Only'],
  ])('asks for deleted roles only with the permission for them: %j', async (permissions, expected) => {
    showRequests()

    renderPage(<Roles {...pageProps(permissions)} />, '/roles?deleted=Only')

    expect(await screen.findByRole('link', { name: expected })).toBeInTheDocument()
  })
})
