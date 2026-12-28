import { screen, within } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import { http, HttpResponse } from 'msw'
import { Route, Routes } from 'react-router'
import { describe, expect, it } from 'vitest'
import type { Process } from '../api'
import { createdAndModified } from '../test/data'
import { renderPage } from '../test/renderPage'
import { server } from '../test/server'
import { ProcessDetails } from './ProcessDetails'

const process: Process = {
  ...createdAndModified('2026-01-01T10:00:00Z'),
  completedOn: '2026-01-01T10:00:12.3Z',
  endedOn: '2026-01-01T10:00:12.3Z',
  id: 'p1',
  name: 'Seed Application Database',
  startedOn: '2026-01-01T10:00:00Z',
  status: 'Completed',
}

function renderDetails() {
  renderPage(
    <Routes>
      <Route path="/processes/:id" element={<ProcessDetails />} />
    </Routes>,
    '/processes/p1',
  )
}

const getRows = () => screen.getAllByRole('term').map((x) => [x.textContent, x.nextElementSibling!.textContent])

describe('ProcessDetails', () => {
  it('shows the values of a process, and nothing to change it', async () => {
    server.use(http.get('/api/v1/processes/p1', () => HttpResponse.json(process)))

    renderDetails()

    expect(await screen.findByRole('heading', { name: 'Seed Application Database', level: 1 })).toBeInTheDocument()
    expect(screen.getAllByRole('term').map((x) => x.textContent)).toEqual(['Status', 'Started', 'Ended', 'Duration', 'Created', 'Modified', 'Id']) // no message
    expect(getRows().slice(0, 4)).toEqual([['Status', 'Completed'], ['Started', expect.stringContaining('2026')], ['Ended', expect.stringContaining('2026')], ['Duration', '12.3 sec']])
    expect(within(screen.getByRole('navigation', { name: 'Breadcrumb' })).getByRole('link', { name: 'Processes' })).toHaveAttribute('href', '/processes')
    expect(screen.getAllByRole('button').map((x) => x.title || x.textContent)).toEqual(['Copy id'])
  })

  it('shows the message of a process that failed', async () => {
    server.use(http.get('/api/v1/processes/p1', () => HttpResponse.json({ ...process, completedOn: undefined, failedOn: process.endedOn, message: 'Something went wrong', status: 'Failed' })))

    renderDetails()

    await screen.findByText('Failed')
    expect(getRows()).toContainEqual(['Message', 'Something went wrong'])
  })

  it('leaves the dates empty of a process that did not start', async () => {
    server.use(http.get('/api/v1/processes/p1', () => HttpResponse.json({ ...process, completedOn: undefined, endedOn: undefined, startedOn: undefined, status: 'NotStarted' })))

    renderDetails()

    await screen.findByText('Not started')
    expect(getRows().slice(0, 4)).toEqual([['Status', 'Not started'], ['Started', ''], ['Ended', ''], ['Duration', '']])
  })

  it('says that a process was not found, and can try again', async () => {
    const user = userEvent.setup()
    let exists = false
    server.use(http.get('/api/v1/processes/p1', () => (exists ? HttpResponse.json(process) : HttpResponse.json({ detail: 'Not found' }, { status: 404 }))))

    renderDetails()

    expect(await screen.findByRole('alert')).toHaveTextContent('Not found')
    expect(screen.getByRole('heading', { name: 'Process', level: 1 })).toBeInTheDocument()
    exists = true

    await user.click(screen.getByRole('button', { name: 'Try again' }))

    expect(await screen.findByRole('heading', { name: 'Seed Application Database', level: 1 })).toBeInTheDocument()
  })
})
