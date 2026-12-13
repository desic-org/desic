import { screen, within } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import { http, HttpResponse } from 'msw'
import { Route, Routes } from 'react-router'
import { describe, expect, it, vi } from 'vitest'
import { pageProps, person } from '../test/data'
import { renderPage } from '../test/renderPage'
import { server } from '../test/server'
import { PersonDetails } from './PersonDetails'

const withContacts = {
  ...person,
  emailAddresses: [
    { address: 'ada@example.com', id: 'e1', isPrimary: true, isVerified: true, source: 'IdentityProvider' as const },
    { address: 'ada@home.example', id: 'e2', isPrimary: false, isVerified: false, source: 'User' as const },
  ],
  phoneNumbers: [],
}
const all = ['people.update', 'people.read-contact-details', 'people.delete']

function load(body: object = withContacts, etag: string | null = '"1"') {
  server.use(http.get('/api/v1/people/2', () => HttpResponse.json(body, etag ? { headers: { ETag: etag } } : undefined)))
}

function renderDetails(permissions: string[] = all, onPersonSaved = vi.fn()) {
  const { unmount } = renderPage(
    <Routes>
      <Route path="/people/:id" element={<PersonDetails {...pageProps(permissions, onPersonSaved)} />} />
    </Routes>,
    '/people/2',
  )
  return { onPersonSaved, unmount }
}

describe('PersonDetails', () => {
  it('shows the person and the contact details', async () => {
    load()

    renderDetails()

    expect(await screen.findByRole('heading', { name: 'Ada Lovelace' })).toBeInTheDocument()
    expect(screen.getByText('Europe/London')).toBeInTheDocument()
    expect(screen.getByText('ada@example.com, primary, verified, from the identity provider')).toBeInTheDocument()
    expect(screen.getByText('ada@home.example')).toBeInTheDocument()
    expect(screen.getByText('None')).toBeInTheDocument()
  })

  it('names a person without values Unnamed person, and one without a display name by the other names', async () => {
    load({ ...person, displayName: null, givenName: null, familyName: null })
    const first = renderDetails([])
    expect(await screen.findByRole('heading', { name: 'Unnamed person' })).toBeInTheDocument()
    first.unmount()

    load({ ...person, displayName: null, givenName: 'Ada', familyName: 'Lovelace' })
    renderDetails([])
    expect(await screen.findByRole('heading', { name: 'Ada Lovelace' })).toBeInTheDocument()
  })

  it('links to the list in the path', async () => {
    const user = userEvent.setup()
    load()
    renderDetails()

    await screen.findByRole('heading', { name: 'Ada Lovelace' })
    const path = within(screen.getByRole('navigation', { name: 'Breadcrumb' }))
    expect(path.getByText('Ada Lovelace')).toHaveAttribute('aria-current', 'page')
    const link = path.getByRole('link', { name: 'People' })
    expect(link).toHaveAttribute('href', '/people')
    await user.click(link)

    expect(window.location.pathname).toBe('/people')
  })

  it('shows the error of an unknown person, and still goes back', async () => {
    const user = userEvent.setup()
    server.use(http.get('/api/v1/people/2', () => HttpResponse.json({ title: 'Person not found' }, { status: 404 })))
    renderDetails()

    expect(await screen.findByRole('alert')).toHaveTextContent('Person not found')
    await user.click(screen.getByRole('link', { name: 'People' }))

    expect(window.location.pathname).toBe('/people')
  })

  const buttons = ['Edit', 'Edit contact details', 'Delete person']
  function visibleButtons() {
    return buttons.filter((name) => screen.queryByRole('button', { name }))
  }

  it('offers nothing to change without a permission to', async () => {
    load()

    renderDetails(['people.read-contact-details'])

    await screen.findByRole('heading', { name: 'Ada Lovelace' })
    expect(visibleButtons()).toEqual([])
    expect(screen.getByText('ada@home.example')).toBeInTheDocument() // what the api returns is shown
  })

  it('offers only to edit the values with people.update', async () => {
    load()

    renderDetails(['people.update'])

    await screen.findByRole('heading', { name: 'Ada Lovelace' })
    expect(visibleButtons()).toEqual(['Edit'])
  })

  it('offers the contact details only with both permissions', async () => {
    load()

    renderDetails(['people.read-contact-details', 'people.update'])

    await screen.findByRole('heading', { name: 'Ada Lovelace' })
    expect(visibleButtons()).toEqual(['Edit', 'Edit contact details'])
  })

  it('offers only to delete with people.delete', async () => {
    load()

    renderDetails(['people.delete'])

    await screen.findByRole('heading', { name: 'Ada Lovelace' })
    expect(visibleButtons()).toEqual(['Delete person'])
  })

  it('shows no contact details and offers none when the api left them out', async () => {
    load(person)

    renderDetails()

    await screen.findByRole('heading', { name: 'Ada Lovelace' })
    expect(screen.queryByRole('heading', { name: 'Email addresses' })).not.toBeInTheDocument()
    expect(visibleButtons()).toEqual(['Edit', 'Delete person'])
  })

  it('does not offer to delete a person who belongs to a user', async () => {
    load({ ...withContacts, userId: '9' })

    renderDetails()

    await screen.findByRole('heading', { name: 'Ada Lovelace' })
    expect(visibleButtons()).toEqual(['Edit', 'Edit contact details'])
  })

  it('does not offer to change without an ETag', async () => {
    load(withContacts, null)

    renderDetails(['people.update', 'people.read-contact-details'])

    await screen.findByRole('heading', { name: 'Ada Lovelace' })
    expect(visibleButtons()).toEqual([])
  })

  it('saves the values with the ETag, and shows them', async () => {
    const user = userEvent.setup()
    let ifMatch: string | null = null
    load()
    server.use(
      http.put('/api/v1/people/2', async ({ request }) => {
        ifMatch = request.headers.get('If-Match')
        return HttpResponse.json({ ...withContacts, ...(await request.json() as object) }, { headers: { ETag: '"2"' } })
      }),
    )
    renderDetails()

    await user.click(await screen.findByRole('button', { name: 'Edit' }))
    const form = screen.getByRole('form', { name: 'Edit person' })
    await user.type(within(form).getByLabelText('Given name'), 'Augusta')
    await user.click(within(form).getByRole('button', { name: 'Save' }))

    expect(await screen.findByText('Augusta')).toBeInTheDocument()
    expect(ifMatch).toBe('"1"')
    expect(screen.queryByRole('form')).not.toBeInTheDocument()
  })

  it('shows the message of the api when the person is an administrator and the caller is not', async () => {
    const user = userEvent.setup()
    load()
    server.use(http.put('/api/v1/people/2', () => HttpResponse.json({ detail: 'Only administrators can change an administrator' }, { status: 403 })))
    renderDetails()

    await user.click(await screen.findByRole('button', { name: 'Edit' }))
    await user.click(screen.getByRole('button', { name: 'Save' }))

    expect(await screen.findByRole('alert')).toHaveTextContent('Only administrators can change an administrator')
  })

  it('reloads after someone else changed the person, so that the next save uses the new ETag', async () => {
    const user = userEvent.setup()
    let current = { etag: '"1"', body: withContacts }
    const sent: (string | null)[] = []
    server.use(
      http.get('/api/v1/people/2', () => HttpResponse.json(current.body, { headers: { ETag: current.etag } })),
      http.put('/api/v1/people/2', ({ request }) => {
        sent.push(request.headers.get('If-Match'))
        return request.headers.get('If-Match') === current.etag
          ? HttpResponse.json(current.body, { headers: { ETag: '"4"' } })
          : HttpResponse.json({}, { status: 412 })
      }),
    )
    renderDetails()

    await user.click(await screen.findByRole('button', { name: 'Edit' }))
    current = { etag: '"3"', body: { ...withContacts, givenName: 'Augusta' } }
    await user.click(screen.getByRole('button', { name: 'Save' }))
    expect(await screen.findByRole('alert')).toHaveTextContent('Someone else changed this')
    await user.click(screen.getByRole('button', { name: 'Reload' }))

    expect(await screen.findByText('Augusta')).toBeInTheDocument()
    await user.click(screen.getByRole('button', { name: 'Edit' }))
    await user.click(screen.getByRole('button', { name: 'Save' }))
    await screen.findByRole('button', { name: 'Edit' })
    expect(sent).toEqual(['"1"', '"3"'])
  })

  it('saves the contact details with the ETag, and shows them', async () => {
    const user = userEvent.setup()
    let ifMatch: string | null = null
    let body: unknown
    load()
    server.use(
      http.put('/api/v1/people/2/contact-details', async ({ request }) => {
        ifMatch = request.headers.get('If-Match')
        body = await request.json()
        return HttpResponse.json({ ...withContacts, phoneNumbers: [{ id: 'p1', isPrimary: true, isVerified: false, number: '+441234', source: 'User' }] }, { headers: { ETag: '"2"' } })
      }),
    )
    renderDetails()

    await user.click(await screen.findByRole('button', { name: 'Edit contact details' }))
    await user.click(screen.getByRole('button', { name: 'Add phone number' }))
    await user.keyboard('+441234')
    await user.click(screen.getByRole('button', { name: 'Save' }))

    expect(await screen.findByText('+441234, primary')).toBeInTheDocument()
    expect(ifMatch).toBe('"1"')
    expect(body).toEqual({
      emailAddresses: [{ address: 'ada@example.com', isPrimary: true }, { address: 'ada@home.example', isPrimary: false }],
      phoneNumbers: [{ number: '+441234', isPrimary: true }],
    })
  })

  it('asks before deleting, moves the focus to the question and back when cancelled', async () => {
    const user = userEvent.setup()
    let deleted = false
    load()
    server.use(http.delete('/api/v1/people/2', () => { deleted = true; return new HttpResponse(null, { status: 204 }) }))
    renderDetails()

    await user.click(await screen.findByRole('button', { name: 'Delete person' }))

    expect(screen.getByText('Delete Ada Lovelace?')).toHaveFocus()
    expect(screen.queryByRole('button', { name: 'Delete person' })).not.toBeInTheDocument()
    await user.click(screen.getByRole('button', { name: 'Cancel' }))

    expect(screen.getByRole('button', { name: 'Delete person' })).toHaveFocus()
    expect(screen.queryByText('Delete Ada Lovelace?')).not.toBeInTheDocument()
    expect(deleted).toBe(false)
  })

  it('deletes the person after the question is confirmed, once even when clicked fast', async () => {
    const user = userEvent.setup()
    let requests = 0
    let answer = () => {}
    const waiting = new Promise<void>((resolve) => (answer = resolve))
    load({ ...person, displayName: null, givenName: 'Ada', familyName: 'Lovelace' })
    server.use(
      http.delete('/api/v1/people/2', async () => {
        requests++
        await waiting
        return new HttpResponse(null, { status: 204 })
      }),
    )
    renderDetails()

    await user.click(await screen.findByRole('button', { name: 'Delete person' }))
    expect(screen.getByText('Delete Ada Lovelace?')).toBeInTheDocument()
    await user.dblClick(screen.getByRole('button', { name: 'Delete' }))
    expect(screen.getByRole('button', { name: 'Delete' })).toBeDisabled()
    expect(screen.getByRole('button', { name: 'Cancel' })).toBeDisabled()

    answer()
    await vi.waitFor(() => expect(window.location.pathname).toBe('/people'))
    expect(requests).toBe(1)
  })

  it('shows the message of the api when the person got a user in the meantime, and lets the user try again', async () => {
    const user = userEvent.setup()
    load()
    server.use(http.delete('/api/v1/people/2', () => HttpResponse.json({ detail: 'The person has a login' }, { status: 409 })))
    renderDetails()

    await user.click(await screen.findByRole('button', { name: 'Delete person' }))
    await user.click(screen.getByRole('button', { name: 'Delete' }))

    expect(await screen.findByRole('alert')).toHaveTextContent('The person has a login')
    expect(screen.getByRole('button', { name: 'Delete' })).toBeEnabled()
    expect(screen.getByRole('button', { name: 'Delete' })).toHaveFocus()
    expect(window.location.pathname).toBe('/people/2')
  })

  it.each([
    ['the own person', '2', 1],
    ['someone else', '3', 0],
  ])('reports the saved person only for %s', async (_, id, reported) => {
    const user = userEvent.setup()
    load()
    server.use(http.put('/api/v1/people/2', () => HttpResponse.json({ ...withContacts, id }, { headers: { ETag: '"2"' } })))
    const { onPersonSaved } = renderDetails()

    await user.click(await screen.findByRole('button', { name: 'Edit' }))
    await user.click(screen.getByRole('button', { name: 'Save' }))

    await screen.findByRole('button', { name: 'Edit' })
    expect(onPersonSaved).toHaveBeenCalledTimes(reported)
  })

  it.each([
    ['person', 'Edit', 'save'],
    ['person', 'Edit', 'cancel'],
    ['person', 'Edit', 'reload'],
    ['contact', 'Edit contact details', 'save'],
    ['contact', 'Edit contact details', 'cancel'],
    ['contact', 'Edit contact details', 'reload'],
  ])('gives the focus back to the button of the %s form after it is closed (%s, %s)', async (form, opener, how) => {
    const user = userEvent.setup()
    server.use(
      http.get('/api/v1/people/2', () => HttpResponse.json(withContacts, { headers: { ETag: '"1"' } })),
      http.put(`/api/v1/people/2${form === 'contact' ? '/contact-details' : ''}`, () =>
        how === 'reload' ? HttpResponse.json({}, { status: 412 }) : HttpResponse.json(withContacts, { headers: { ETag: '"2"' } }),
      ),
    )
        renderDetails()

    await user.click(await screen.findByRole('button', { name: opener }))
    await user.click(screen.getByRole('button', { name: how === 'cancel' ? 'Cancel' : 'Save' }))
    if (how === 'reload') await user.click(await screen.findByRole('button', { name: 'Reload' }))

    await vi.waitFor(() => expect(screen.getByRole('button', { name: opener })).toHaveFocus())
  })

  it('reloads the contact details after someone else changed the person, so that the next save uses the new ETag', async () => {
    const user = userEvent.setup()
    let current = { etag: '"1"', body: withContacts }
    const sent: (string | null)[] = []
    server.use(
      http.get('/api/v1/people/2', () => HttpResponse.json(current.body, { headers: { ETag: current.etag } })),
      http.put('/api/v1/people/2/contact-details', ({ request }) => {
        sent.push(request.headers.get('If-Match'))
        return request.headers.get('If-Match') === current.etag
          ? HttpResponse.json(current.body, { headers: { ETag: '"4"' } })
          : HttpResponse.json({}, { status: 412 })
      }),
    )
    renderDetails()

    await user.click(await screen.findByRole('button', { name: 'Edit contact details' }))
    current = { etag: '"3"', body: { ...withContacts, givenName: 'Augusta' } }
    await user.click(screen.getByRole('button', { name: 'Save' }))
    expect(await screen.findByRole('alert')).toHaveTextContent('Someone else changed this')
    await user.click(screen.getByRole('button', { name: 'Reload' }))

    expect(await screen.findByText('Augusta')).toBeInTheDocument()
    await user.click(screen.getByRole('button', { name: 'Edit contact details' }))
    await user.click(screen.getByRole('button', { name: 'Save' }))
    await screen.findByRole('button', { name: 'Edit contact details' })
    expect(sent).toEqual(['"1"', '"3"'])
  })
  it('opens the form again with the values of the new version when Reload answers after editing started', async () => {
    const user = userEvent.setup()
    const old = { ...person, givenName: 'Old given', emailAddresses: [{ address: 'old@example.com', id: 'e1', isPrimary: true, isVerified: false, source: 'User' as const }] }
    const changed = { ...person, givenName: 'Changed by someone else', emailAddresses: [{ address: 'new@example.com', id: 'e1', isPrimary: true, isVerified: false, source: 'User' as const }] }
    let loads = 0
    let release = () => {}
    const gate = new Promise<void>((resolve) => (release = resolve))
    const saved: unknown[] = []
    server.use(
      http.get('/api/v1/people/2', async () => {
        loads++
        if (loads === 1) return HttpResponse.json(old, { headers: { ETag: '"1"' } })
        await gate // the answer of Reload, which arrives after the form was opened again
        return HttpResponse.json(changed, { headers: { ETag: '"3"' } })
      }),
      http.put('/api/v1/people/2', async ({ request }) => {
        if (request.headers.get('If-Match') !== '"3"') return HttpResponse.json({}, { status: 412 })
        saved.push(await request.json())
        return HttpResponse.json(changed, { headers: { ETag: '"4"' } })
      }),
    )
    renderDetails()

    await user.click(await screen.findByRole('button', { name: 'Edit' }))
    await user.click(screen.getByRole('button', { name: 'Save' }))
    await user.click(await screen.findByRole('button', { name: 'Reload' }))
    await user.click(await screen.findByRole('button', { name: 'Edit' })) // the old values are still shown while Reload loads
    release()
    await vi.waitFor(() => expect(screen.getByLabelText('Given name')).toHaveValue('Changed by someone else'))
    await user.click(screen.getByRole('button', { name: 'Save' }))

    await screen.findByRole('button', { name: 'Edit' })
    expect(saved).toHaveLength(1)
    expect(JSON.stringify(saved[0])).toContain('Changed by someone else')
  })

  it('opens the contact details form again with the values of the new version when Reload answers after editing started', async () => {
    const user = userEvent.setup()
    const old = { ...person, givenName: 'Old given', emailAddresses: [{ address: 'old@example.com', id: 'e1', isPrimary: true, isVerified: false, source: 'User' as const }] }
    const changed = { ...person, givenName: 'Changed by someone else', emailAddresses: [{ address: 'new@example.com', id: 'e1', isPrimary: true, isVerified: false, source: 'User' as const }] }
    let loads = 0
    let release = () => {}
    const gate = new Promise<void>((resolve) => (release = resolve))
    const saved: unknown[] = []
    server.use(
      http.get('/api/v1/people/2', async () => {
        loads++
        if (loads === 1) return HttpResponse.json(old, { headers: { ETag: '"1"' } })
        await gate // the answer of Reload, which arrives after the form was opened again
        return HttpResponse.json(changed, { headers: { ETag: '"3"' } })
      }),
      http.put('/api/v1/people/2/contact-details', async ({ request }) => {
        if (request.headers.get('If-Match') !== '"3"') return HttpResponse.json({}, { status: 412 })
        saved.push(await request.json())
        return HttpResponse.json(changed, { headers: { ETag: '"4"' } })
      }),
    )
    renderDetails()

    await user.click(await screen.findByRole('button', { name: 'Edit contact details' }))
    await user.click(screen.getByRole('button', { name: 'Save' }))
    await user.click(await screen.findByRole('button', { name: 'Reload' }))
    await user.click(await screen.findByRole('button', { name: 'Edit contact details' })) // the old values are still shown while Reload loads
    release()
    await vi.waitFor(() => expect(screen.getByDisplayValue('new@example.com')).toBeInTheDocument())
    await user.click(screen.getByRole('button', { name: 'Save' }))

    await screen.findByRole('button', { name: 'Edit contact details' })
    expect(saved).toHaveLength(1)
    expect(JSON.stringify(saved[0])).toContain('new@example.com')
  })
})
