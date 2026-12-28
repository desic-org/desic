import { screen, within } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import { http, HttpResponse } from 'msw'
import { Route, Routes } from 'react-router'
import { describe, expect, it } from 'vitest'
import { createdAndModified } from '../test/data'
import { renderPage } from '../test/renderPage'
import { server } from '../test/server'
import { LabelDetails } from './LabelDetails'

const label = { ...createdAndModified('2026-01-01T10:00:00Z'), id: 'l1', name: 'System' }

function renderDetails() {
  renderPage(
    <Routes>
      <Route path="/labels/:id" element={<LabelDetails />} />
    </Routes>,
    '/labels/l1',
  )
}

describe('LabelDetails', () => {
  it('shows the values of a label, and nothing to change it', async () => {
    server.use(http.get('/api/v1/labels/l1', () => HttpResponse.json(label)))

    renderDetails()

    expect(await screen.findByRole('heading', { name: 'System', level: 1 })).toBeInTheDocument()
    expect(screen.getAllByRole('term').map((x) => x.textContent)).toEqual(['Name', 'Created', 'Modified', 'Id'])
    expect(within(screen.getByRole('navigation', { name: 'Breadcrumb' })).getByRole('link', { name: 'Labels' })).toHaveAttribute('href', '/labels')
    expect(screen.getAllByRole('button').map((x) => x.title || x.textContent)).toEqual(['Copy id'])
  })

  it('says that a label was not found, and can try again', async () => {
    const user = userEvent.setup()
    let exists = false
    server.use(http.get('/api/v1/labels/l1', () => (exists ? HttpResponse.json(label) : HttpResponse.json({ detail: 'Not found' }, { status: 404 }))))

    renderDetails()

    expect(await screen.findByRole('alert')).toHaveTextContent('Not found')
    expect(screen.getByRole('heading', { name: 'Label', level: 1 })).toBeInTheDocument()
    exists = true

    await user.click(screen.getByRole('button', { name: 'Try again' }))

    expect(await screen.findByRole('heading', { name: 'System', level: 1 })).toBeInTheDocument()
  })
})
