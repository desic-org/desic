import { screen, within } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import { http, HttpResponse } from 'msw'
import { Route, Routes } from 'react-router'
import { describe, expect, it } from 'vitest'
import { renderPage } from '../test/renderPage'
import { server } from '../test/server'
import { EntityTypeDetails } from './EntityTypeDetails'

function renderDetails() {
  renderPage(
    <Routes>
      <Route path="/entity-types/:id" element={<EntityTypeDetails />} />
    </Routes>,
    '/entity-types/e1',
  )
}

describe('EntityTypeDetails', () => {
  it('shows the values of an entity type, and nothing to change it', async () => {
    server.use(http.get('/api/v1/entity-types/e1', () => HttpResponse.json({ id: 'e1', key: 'user', name: 'User' })))

    renderDetails()

    expect(await screen.findByRole('heading', { name: 'User', level: 1 })).toBeInTheDocument()
    expect(screen.getAllByRole('term').map((x) => x.textContent)).toEqual(['Key', 'Name', 'Id'])
    expect(screen.getAllByRole('definition').map((x) => x.textContent?.trim())).toEqual(['user', 'User', expect.stringMatching(/^e1/)])
    expect(within(screen.getByRole('navigation', { name: 'Breadcrumb' })).getByRole('link', { name: 'Entity types' })).toHaveAttribute('href', '/entity-types')
    expect(screen.getAllByRole('button').map((x) => x.title || x.textContent)).toEqual(['Copy id'])
  })

  it('says that an entity type was not found, and can try again', async () => {
    const user = userEvent.setup()
    let exists = false
    server.use(http.get('/api/v1/entity-types/e1', () => (exists ? HttpResponse.json({ id: 'e1', key: 'user', name: 'User' }) : HttpResponse.json({ detail: 'Not found' }, { status: 404 }))))

    renderDetails()

    expect(await screen.findByRole('alert')).toHaveTextContent('Not found')
    expect(screen.getByRole('heading', { name: 'Entity type', level: 1 })).toBeInTheDocument()
    exists = true

    await user.click(screen.getByRole('button', { name: 'Try again' }))

    expect(await screen.findByRole('heading', { name: 'User', level: 1 })).toBeInTheDocument()
    expect(screen.queryByRole('alert')).not.toBeInTheDocument()
  })
})
