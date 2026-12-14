import { screen } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import { http, HttpResponse } from 'msw'
import { Route, Routes } from 'react-router'
import { beforeEach, describe, expect, it, vi } from 'vitest'
import { choiceLists, person } from '../test/data'
import { renderPage } from '../test/renderPage'
import { server } from '../test/server'
import { AddPerson } from './AddPerson'

beforeEach(() => server.use(...choiceLists)) // for the form of a person

function renderForm() {
  renderPage(
    <Routes>
      <Route path="/people/new" element={<AddPerson />} />
    </Routes>,
    '/people/new',
  )
}

describe('AddPerson', () => {
  it('sends the values and opens the new person', async () => {
    const user = userEvent.setup()
    let body: unknown
    server.use(
      http.post('/api/v1/people', async ({ request }) => {
        body = await request.json()
        return HttpResponse.json({ ...person, id: '7' }, { status: 201 })
      }),
    )
    renderForm()

    expect(screen.getByLabelText('Locale')).toHaveValue('Not set')
    expect(screen.getByLabelText('Time zone')).toHaveValue('Not set')
    await user.type(screen.getByLabelText('Display name'), 'Grace Hopper')
    await user.click(screen.getByRole('button', { name: 'Save' }))

    await vi.waitFor(() => expect(window.location.pathname).toBe('/people/7'))
    expect(body).toEqual({ displayName: 'Grace Hopper', familyName: null, givenName: null, locale: null, timeZone: null })
  })

  it('needs only a given and a family name', async () => {
    const user = userEvent.setup()
    let body: unknown
    server.use(
      http.post('/api/v1/people', async ({ request }) => {
        body = await request.json()
        return HttpResponse.json({ ...person, id: '7' }, { status: 201 })
      }),
    )
    renderForm()

    await user.type(screen.getByLabelText('Given name'), 'Grace')
    await user.type(screen.getByLabelText('Family name'), 'Hopper')
    await user.click(screen.getByRole('button', { name: 'Save' }))

    await vi.waitFor(() => expect(window.location.pathname).toBe('/people/7'))
    expect(body).toEqual({ displayName: 'Grace Hopper', familyName: 'Hopper', givenName: 'Grace', locale: null, timeZone: null })
  })

  it('goes to the list without creating anything when it is cancelled', async () => {
    const user = userEvent.setup()
    let posts = 0
    server.use(
      http.post('/api/v1/people', () => {
        posts++
        return HttpResponse.json({ ...person, id: '7' }, { status: 201 })
      }),
    )
    renderForm()

    await user.type(screen.getByLabelText('Display name'), 'Grace Hopper')
    await user.click(screen.getByRole('button', { name: 'Cancel' }))

    expect(window.location.pathname).toBe('/people')
    expect(posts).toBe(0)
  })

  it('shows a rejected value at its field and keeps the form open', async () => {
    const user = userEvent.setup()
    server.use(http.post('/api/v1/people', () => HttpResponse.json({ errors: { Locale: ['Not a locale.'] } }, { status: 400 })))
    renderForm()

    await user.type(screen.getByLabelText('Display name'), 'Ada')
    await user.type(screen.getByLabelText('Locale'), 'dutch')
    await user.click(await screen.findByRole('option', { name: 'Dutch (Netherlands)' }))
    await user.click(screen.getByRole('button', { name: 'Save' }))

    await vi.waitFor(() => expect(screen.getByLabelText('Locale')).toHaveAccessibleDescription('Not a locale.'))
    expect(screen.getByLabelText('Locale')).toHaveValue('Dutch (Netherlands)')
    expect(window.location.pathname).toBe('/people/new')
  })

  it('creates the person once, also when Save is clicked twice', async () => {
    const user = userEvent.setup()
    let finish = () => {}
    const finished = new Promise<void>((resolve) => (finish = resolve))
    let posts = 0
    server.use(
      http.post('/api/v1/people', async () => {
        posts++
        await finished
        return HttpResponse.json({ ...person, id: '7' }, { status: 201 })
      }),
    )
    renderForm()

    await user.type(screen.getByLabelText('Display name'), 'Ada')
    await user.dblClick(screen.getByRole('button', { name: 'Save' }))
    finish()

    await vi.waitFor(() => expect(window.location.pathname).toBe('/people/7'))
    expect(posts).toBe(1)
  })
})
