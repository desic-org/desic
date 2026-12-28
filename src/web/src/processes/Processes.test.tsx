import { screen, within } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import { http, HttpResponse } from 'msw'
import { describe, expect, it } from 'vitest'
import { createdAndModified } from '../test/data'
import { renderPage } from '../test/renderPage'
import { server } from '../test/server'
import { Processes } from './Processes'

// answers with a failed process whose name is the query that was sent, without the parameters that every list sends
function showRequests() {
  server.use(
    http.get('/api/v1/processes', ({ request }) => {
      const query = [...new URL(request.url).searchParams].filter(([name]) => !['Count', 'IncludeTotalCount', 'StartIndex'].includes(name))
      const dates = { endedOn: '2026-01-15T12:01:05Z', failedOn: '2026-01-15T12:01:05Z', startedOn: '2026-01-15T12:00:00Z' }
      const process = { ...createdAndModified('2027-03-15T12:00:00Z'), ...dates, id: 'p1', message: 'Something went wrong', name: query.map((x) => x.join('=')).join('&'), status: 'Failed' }
      return HttpResponse.json({ items: [process], startIndex: 0, totalCount: 1 })
    }),
  )
}

describe('Processes', () => {
  it('starts with the newest process, each with a link to its page, and nothing to change them', async () => {
    showRequests()

    renderPage(<Processes />, '/processes')

    expect(await screen.findByRole('link', { name: 'Asc=false&OrderBy=StartedOn' })).toHaveAttribute('href', '/processes/p1')
    expect(window.location.search).toBe('')
    expect(screen.getAllByRole('columnheader').map((x) => x.textContent.replace(/[▲▼]/, ''))).toEqual(['Name', 'Status', 'Started', 'Ended', 'Duration'])
    expect(screen.getAllByRole('cell').slice(1).map((x) => x.textContent)).toEqual(['Failed', expect.stringContaining('2026'), expect.stringContaining('2026'), '1 min 5 sec'])
    expect(screen.queryByRole('link', { name: 'Add' })).not.toBeInTheDocument()
  })

  it('keeps another order in the address, also the one by name', async () => {
    const user = userEvent.setup()
    showRequests()
    renderPage(<Processes />, '/processes')

    await user.click(await screen.findByRole('button', { name: /^Name/ }))

    expect(await screen.findByRole('link', { name: 'Asc=true&OrderBy=Name' })).toBeInTheDocument()
    expect(window.location.search).toBe('?sort=Name')
  })

  it('filters by status, next to a part of the name', async () => {
    const user = userEvent.setup()
    showRequests()
    renderPage(<Processes />, '/processes?nameContains=seed')

    await user.click(await screen.findByRole('button', { name: 'Filter, 1 active' }))
    await user.selectOptions(screen.getByRole('combobox', { name: 'Filter by' }), 'Status')
    const status = screen.getByRole('combobox', { name: 'Status' })
    expect(within(status).getAllByRole('option').map((x) => x.textContent)).toEqual(['Any', 'Not started', 'Started', 'Failed', 'Completed'])
    await user.selectOptions(status, 'Not started')
    await user.click(screen.getByRole('button', { name: 'Apply' }))

    expect(await screen.findByRole('link', { name: 'Asc=false&OrderBy=StartedOn&NameContains=seed&Status=NotStarted' })).toBeInTheDocument()
    expect(window.location.search).toBe('?nameContains=seed&status=NotStarted')
  })
})
