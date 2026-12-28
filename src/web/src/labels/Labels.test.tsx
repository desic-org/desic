import { screen } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import { http, HttpResponse } from 'msw'
import { describe, expect, it } from 'vitest'
import { createdAndModified } from '../test/data'
import { renderPage } from '../test/renderPage'
import { server } from '../test/server'
import { Labels } from './Labels'

// answers with a label whose name is the query that was sent, without the parameters that every list sends
function showRequests() {
  server.use(
    http.get('/api/v1/labels', ({ request }) => {
      const query = [...new URL(request.url).searchParams].filter(([name]) => !['Asc', 'Count', 'IncludeTotalCount', 'StartIndex'].includes(name))
      return HttpResponse.json({ items: [{ ...createdAndModified('2026-01-15T12:00:00Z', '2027-03-15T12:00:00Z'), id: 'l1', name: query.map((x) => x.join('=')).join('&') }], startIndex: 0, totalCount: 1 })
    }),
  )
}

describe('Labels', () => {
  it('shows the labels by name, each with a link to its page, and nothing to change them', async () => {
    showRequests()

    renderPage(<Labels />)

    expect(await screen.findByRole('row', { name: /^OrderBy=Name .*2026.*2027/ })).toBeInTheDocument()
    expect(screen.getByRole('link', { name: 'OrderBy=Name' })).toHaveAttribute('href', '/labels/l1')
    expect(screen.queryByRole('link', { name: 'Add' })).not.toBeInTheDocument()
  })

  it('filters by a part of the name', async () => {
    const user = userEvent.setup()
    showRequests()
    renderPage(<Labels />)

    await user.click(await screen.findByRole('button', { name: 'Filter' }))
    await user.type(screen.getByRole('searchbox', { name: 'Name contains' }), 'sys{Enter}')

    expect(await screen.findByRole('link', { name: 'OrderBy=Name&NameContains=sys' })).toBeInTheDocument()
  })
})
