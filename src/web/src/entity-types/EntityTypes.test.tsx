import { screen } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import { http, HttpResponse } from 'msw'
import { describe, expect, it } from 'vitest'
import { renderPage } from '../test/renderPage'
import { server } from '../test/server'
import { EntityTypes } from './EntityTypes'

// answers with an entity type whose name is the query that was sent, without the parameters that every list sends
function showRequests() {
  server.use(
    http.get('/api/v1/entity-types', ({ request }) => {
      const query = [...new URL(request.url).searchParams].filter(([name]) => !['Asc', 'Count', 'IncludeTotalCount', 'StartIndex'].includes(name))
      return HttpResponse.json({ items: [{ id: 'e1', key: 'user', name: query.map((x) => x.join('=')).join('&') }], startIndex: 0, totalCount: 1 })
    }),
  )
}

describe('EntityTypes', () => {
  it('shows the entity types by name, each with a link to its page, and nothing to change them', async () => {
    showRequests()

    renderPage(<EntityTypes />)

    expect(await screen.findByRole('row', { name: 'OrderBy=Name user' })).toBeInTheDocument()
    expect(screen.getAllByRole('columnheader').map((x) => x.textContent)).toEqual(['Name▲', 'Key'])
    expect(screen.getByRole('link', { name: 'OrderBy=Name' })).toHaveAttribute('href', '/entity-types/e1')
    expect(screen.queryByRole('link', { name: 'Add' })).not.toBeInTheDocument()
  })

  it('sorts by key', async () => {
    const user = userEvent.setup()
    showRequests()
    renderPage(<EntityTypes />)

    await user.click(await screen.findByRole('button', { name: 'Key' }))

    expect(await screen.findByRole('link', { name: 'OrderBy=Key' })).toBeInTheDocument()
  })

  it.each([
    ['Name contains', 'Us', 'NameContains=Us'],
    ['Key', 'user', 'Key=user'],
  ])('filters by "%s"', async (label, text, expected) => {
    const user = userEvent.setup()
    showRequests()
    renderPage(<EntityTypes />)

    await user.click(await screen.findByRole('button', { name: 'Filter' }))
    await user.selectOptions(screen.getByRole('combobox', { name: 'Filter by' }), label)
    await user.type(screen.getByRole('searchbox', { name: label }), `${text}{Enter}`)

    expect(await screen.findByRole('link', { name: `OrderBy=Name&${expected}` })).toBeInTheDocument()
  })
})
