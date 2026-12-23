import { act, screen, within } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import { http, HttpResponse } from 'msw'
import { Route, Routes } from 'react-router'
import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest'
import { getBrowserTimeZone } from '../shared/forms/choices'
import { choiceLists, pageProps, person, personWithContactDetails } from '../test/data'
import { renderPage } from '../test/renderPage'
import { server } from '../test/server'
import { EditPerson, EditPersonContactDetails } from './EditPerson'

beforeEach(() => server.use(...choiceLists)) // for the form of a person

function renderAt(address: string, permissions: string[] = []) {
  const onPersonSaved = vi.fn()
  const props = pageProps(permissions, onPersonSaved)
  renderPage(
    <Routes>
      <Route path="/people/:id/edit" element={<EditPerson {...props} />} />
      <Route path="/people/:id/contact-details/edit" element={<EditPersonContactDetails {...props} />} />
    </Routes>,
    address,
  )
  return onPersonSaved
}

describe.each([
  ['EditPerson', '/people/2/edit', '/api/v1/people/2', 'Edit person', 'Edit'],
  ['EditPersonContactDetails', '/people/2/contact-details/edit', '/api/v1/people/2/contact-details', 'Edit contact details', 'Edit contact details'],
])('%s', (_, address, putAddress, name, current) => {
  it('has a form with the name of the heading, and a path to the person and the list', async () => {
    server.use(http.get('/api/v1/people/2', () => HttpResponse.json(personWithContactDetails, { headers: { ETag: '"1"' } })))
    renderAt(address)

    expect(await screen.findByRole('form', { name })).toBeInTheDocument()
    expect(screen.getByRole('heading', { name, level: 1 })).toBeInTheDocument()
    const path = within(screen.getByRole('navigation', { name: 'Breadcrumb' }))
    expect(path.getByRole('link', { name: 'People' })).toHaveAttribute('href', '/people')
    expect(path.getByRole('link', { name: 'Ada Lovelace' })).toHaveAttribute('href', '/people/2')
    expect(path.getByText(current)).toHaveAttribute('aria-current', 'page')
  })

  it.each([
    ['the own person', '2', 1],
    ['someone else', '3', 0],
  ])('returns to the person after saving, and reports the saved person only for %s', async (_, id, reported) => {
    const user = userEvent.setup()
    server.use(
      http.get('/api/v1/people/2', () => HttpResponse.json(personWithContactDetails, { headers: { ETag: '"1"' } })),
      http.put(putAddress, () => HttpResponse.json({ ...personWithContactDetails, id }, { headers: { ETag: '"2"' } })),
    )
    const onPersonSaved = renderAt(address)

    await user.click(await screen.findByRole('button', { name: 'Save' }))

    await vi.waitFor(() => expect(window.location.pathname).toBe('/people/2'))
    expect(onPersonSaved).toHaveBeenCalledTimes(reported)
  })

  it('says that a deleted person is not found, and does not ask for them, also with the permission', async () => {
    const asked: string[] = []
    server.use(
      http.get('/api/v1/people/2', ({ request }) => {
        asked.push(new URL(request.url).search)
        return HttpResponse.json({ detail: 'Not found' }, { status: 404 })
      }),
    )
    renderAt(address, ['people.read-deleted'])

    expect(await screen.findByRole('alert')).toHaveTextContent('Not found')
    expect(screen.queryByRole('form')).not.toBeInTheDocument()
    expect(asked).toEqual([''])
  })

  it('offers Reload after someone else changed the person, and then saves with the new ETag', async () => {
    const user = userEvent.setup()
    let etag = '"1"'
    const sent: (string | null)[] = []
    server.use(
      http.get('/api/v1/people/2', () => HttpResponse.json(personWithContactDetails, { headers: { ETag: etag } })),
      http.put(putAddress, ({ request }) => {
        sent.push(request.headers.get('If-Match'))
        return sent.at(-1) === etag ? HttpResponse.json(personWithContactDetails, { headers: { ETag: '"4"' } }) : HttpResponse.json({}, { status: 412 })
      }),
    )
    renderAt(address)

    await screen.findByRole('form')
    etag = '"3"'
    await user.click(screen.getByRole('button', { name: 'Save' }))
    await user.click(await screen.findByRole('button', { name: 'Reload' }))
    await user.click(await screen.findByRole('button', { name: 'Save' }))

    await vi.waitFor(() => expect(window.location.pathname).toBe('/people/2'))
    expect(sent).toEqual(['"1"', '"3"'])
  })
})

describe('EditPerson', () => {
  it('says Not set for no locale', async () => {
    server.use(http.get('/api/v1/people/2', () => HttpResponse.json(person, { headers: { ETag: '"1"' } })))
    renderAt('/people/2/edit')

    expect(await screen.findByRole('combobox', { name: 'Locale' })).toHaveValue('Not set')
  })
})

describe('EditPersonContactDetails', () => {
  const timeZone = getBrowserTimeZone()
  afterEach(() => {
    vi.stubEnv('TZ', timeZone) // unstubAllEnvs alone doesn't bring it back
    vi.unstubAllEnvs()
  })

  it('starts a new phone number without a country for someone without a time zone, since the one of the browser is not theirs', async () => {
    const user = userEvent.setup()
    vi.stubEnv('TZ', 'Asia/Kolkata')
    server.use(http.get('/api/v1/people/2', () => HttpResponse.json({ ...person, timeZone: null }, { headers: { ETag: '"1"' } })))
    renderAt('/people/2/contact-details/edit')
    await screen.findByRole('form')
    await act(() => new Promise((resolve) => setTimeout(resolve, 100))) // the list of time zones; nothing shows when it is there

    await user.click(screen.getByRole('button', { name: 'Add phone number' }))

    expect(screen.getByLabelText('Country 1')).toHaveValue('No country')
  })

  it('sends the contact details with the ETag', async () => {
    const user = userEvent.setup()
    let ifMatch: string | null = null
    let body: unknown
    server.use(
      http.get('/api/v1/people/2', () => HttpResponse.json(personWithContactDetails, { headers: { ETag: '"1"' } })),
      http.put('/api/v1/people/2/contact-details', async ({ request }) => {
        ifMatch = request.headers.get('If-Match')
        body = await request.json()
        return HttpResponse.json(person, { headers: { ETag: '"2"' } })
      }),
    )
    renderAt('/people/2/contact-details/edit')

    await user.click(await screen.findByRole('button', { name: 'Add phone number' }))
    await user.type(screen.getByLabelText('Phone number 1'), '+442079460958')
    await user.click(screen.getByRole('button', { name: 'Save' }))

    await vi.waitFor(() => expect(window.location.pathname).toBe('/people/2'))
    expect(ifMatch).toBe('"1"')
    expect(body).toEqual({
      emailAddresses: [{ address: 'ada@example.com', isPrimary: true }, { address: 'ada@home.example', isPrimary: false }],
      phoneNumbers: [{ number: '+442079460958', isPrimary: true }],
    })
  })
})
