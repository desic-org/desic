import { screen, within } from '@testing-library/react'
import { http, HttpResponse } from 'msw'
import { Route, Routes } from 'react-router'
import { describe, expect, it } from 'vitest'
import { ItemPages } from '../itemPages'
import { userItem } from '../test/data'
import { renderPage } from '../test/renderPage'
import { server } from '../test/server'
import { UserDetails } from './UserDetails'

function load(body: object = userItem) {
  server.use(http.get('/api/v1/users/1', () => HttpResponse.json(body)))
}

function renderDetails() {
  return renderPage(
    <Routes>
      <Route path="/users/:id" element={<UserDetails />} />
    </Routes>,
    '/users/1',
  )
}

const valueOf = (name: string) => screen.getByText(name).nextElementSibling?.textContent

describe('UserDetails', () => {
  it.each([
    ['who is active', {}, ['ada.lovelace', 'Ada Lovelace', 'Yes']],
    ['without a name who is not active', { displayName: undefined, isActive: false }, ['ada.lovelace', 'Not set', 'No']],
  ])('shows the values of a user %s', async (_, values, expected) => {
    load({ ...userItem, ...values })

    renderDetails()

    expect(await screen.findByRole('heading', { name: 'ada.lovelace' })).toBeInTheDocument()
    expect(['Username', 'Name', 'Active'].map(valueOf)).toEqual(expected)
    expect(valueOf('Created')).toMatch(/ by System$/)
    expect(valueOf('Modified')).toMatch(/ by System$/)
    expect(within(screen.getByRole('navigation', { name: 'Breadcrumb' })).getByText('ada.lovelace')).toHaveAttribute('aria-current', 'page')
  })

  it.each([
    ['Ada Lovelace', 'Ada Lovelace'],
    [undefined, 'View person'],
  ])('links to the person of the user, with the name %s', async (displayName, text) => {
    load({ ...userItem, displayName })

    renderPage(
      <ItemPages value={(type, id) => `/${type}/${id}`}>
        <Routes>
          <Route path="/users/:id" element={<UserDetails />} />
        </Routes>
      </ItemPages>,
      '/users/1',
    )

    expect(await screen.findByRole('link', { name: text })).toHaveAttribute('href', '/pers/2')
  })

  it('shows the error of an unknown user, with the path to the list', async () => {
    server.use(http.get('/api/v1/users/1', () => HttpResponse.json({ detail: "User with id '1' was not found" }, { status: 404 })))

    renderDetails()

    expect(await screen.findByRole('alert')).toHaveTextContent("User with id '1' was not found")
    expect(screen.getByRole('heading', { name: 'User' })).toBeInTheDocument()
    expect(screen.getByRole('link', { name: 'Users' })).toHaveAttribute('href', '/users')
  })
})
