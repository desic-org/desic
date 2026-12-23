import { act, screen, within } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import { http, HttpResponse } from 'msw'
import { Route, Routes } from 'react-router'
import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest'
import { getBrowserTimeZone } from '../shared/forms/choices'
import { choiceLists, pageProps, person, personWithContactDetails } from '../test/data'
import { renderPage } from '../test/renderPage'
import { server } from '../test/server'
import { EditMyContactDetails, EditMyDetails } from './EditMyDetails'

beforeEach(() => server.use(...choiceLists)) // for the form of a person

function renderAt(address: string) {
  const onPersonSaved = vi.fn()
  const props = pageProps([], onPersonSaved)
  renderPage(
    <Routes>
      <Route path="/profile/edit" element={<EditMyDetails {...props} />} />
      <Route path="/profile/contact-details/edit" element={<EditMyContactDetails {...props} />} />
    </Routes>,
    address,
  )
  return onPersonSaved
}

const values = { displayName: 'Ada Lovelace', familyName: 'Lovelace', givenName: null, locale: null, timeZone: 'Europe/London' }
const contactDetails = {
  emailAddresses: [{ address: 'ada@example.com', isPrimary: true }, { address: 'ada@home.example', isPrimary: false }],
  phoneNumbers: [],
}

describe.each([
  ['EditMyDetails', '/profile/edit', '/api/v1/me/person', 'Edit your details', 'Edit', values],
  ['EditMyContactDetails', '/profile/contact-details/edit', '/api/v1/me/person/contact-details', 'Edit your contact details', 'Edit contact details', contactDetails],
])('%s', (_, address, putAddress, name, current, expected) => {
  it('has a form with the name of the heading, and a path to the profile', async () => {
    server.use(http.get('/api/v1/me/person', () => HttpResponse.json(personWithContactDetails, { headers: { ETag: '"1"' } })))
    renderAt(address)

    expect(await screen.findByRole('form', { name })).toBeInTheDocument()
    expect(screen.getByRole('heading', { name, level: 1 })).toBeInTheDocument()
    const path = within(screen.getByRole('navigation', { name: 'Breadcrumb' }))
    expect(path.getByRole('link', { name: 'Profile' })).toHaveAttribute('href', '/profile')
    expect(path.getByText(current)).toHaveAttribute('aria-current', 'page')
  })

  it('sends the values with the ETag, reports the saved person and returns to the profile', async () => {
    const user = userEvent.setup()
    let ifMatch: string | null = null
    let body: unknown
    const saved = { ...personWithContactDetails, displayName: 'Saved' }
    server.use(
      http.get('/api/v1/me/person', () => HttpResponse.json(personWithContactDetails, { headers: { ETag: '"1"' } })),
      http.put(putAddress, async ({ request }) => {
        ifMatch = request.headers.get('If-Match')
        body = await request.json()
        return HttpResponse.json(saved, { headers: { ETag: '"2"' } })
      }),
    )
    const onPersonSaved = renderAt(address)

    await user.click(await screen.findByRole('button', { name: 'Save' }))

    await vi.waitFor(() => expect(window.location.pathname).toBe('/profile'))
    expect(ifMatch).toBe('"1"')
    expect(body).toEqual(expected)
    expect(onPersonSaved).toHaveBeenCalledExactlyOnceWith(saved)
  })

  it('offers Reload after someone else changed the person, and then saves with the new ETag', async () => {
    const user = userEvent.setup()
    let etag = '"1"'
    const sent: (string | null)[] = []
    server.use(
      http.get('/api/v1/me/person', () => HttpResponse.json(personWithContactDetails, { headers: { ETag: etag } })),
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

    await vi.waitFor(() => expect(window.location.pathname).toBe('/profile'))
    expect(sent).toEqual(['"1"', '"3"'])
  })
})

describe('EditMyContactDetails', () => {
  const timeZone = getBrowserTimeZone()
  afterEach(() => {
    vi.stubEnv('TZ', timeZone) // unstubAllEnvs alone doesn't bring it back
    vi.unstubAllEnvs()
  })

  it.each([
    ["the browser's time zone when none is saved", null, 'India (+91)'],
    ['the saved time zone', 'Europe/London', 'United Kingdom (+44)'],
    ['a saved time zone without a country', 'UTC', 'No country'],
  ])('starts a new phone number with the country of %s', async (_, timeZone, country) => {
    const user = userEvent.setup()
    vi.stubEnv('TZ', 'Asia/Kolkata')
    server.use(http.get('/api/v1/me/person', () => HttpResponse.json({ ...person, timeZone }, { headers: { ETag: '"1"' } })))
    renderAt('/profile/contact-details/edit')
    await screen.findByRole('form')
    await act(() => new Promise((resolve) => setTimeout(resolve, 100))) // the list of time zones; nothing shows when it is there

    await vi.waitFor(async () => {
      await user.click(screen.getByRole('button', { name: 'Add phone number' }))
      expect(screen.getAllByLabelText(/^Country/).at(-1)).toHaveValue(country)
    })
  })
})

describe('EditMyDetails', () => {
  it('says Same as my browser for no locale', async () => {
    server.use(http.get('/api/v1/me/person', () => HttpResponse.json(person, { headers: { ETag: '"1"' } })))
    renderAt('/profile/edit')

    expect(await screen.findByRole('combobox', { name: 'Locale' })).toHaveValue('Same as my browser')
  })
})
