import { render, screen, within } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import { http, HttpResponse } from 'msw'
import { describe, expect, it, vi } from 'vitest'
import { person } from '../test/data'
import { server } from '../test/server'
import { MyDetails } from './MyDetails'

describe('MyDetails', () => {
  it('shows the details, with Not set for empty values', async () => {
    server.use(http.get('/api/v1/me/person', () => HttpResponse.json(person, { headers: { ETag: '"1"' } })))

    render(<MyDetails onSaved={vi.fn()} />)

    const section = (await screen.findByRole('heading', { name: 'Your details' })).closest('section')!
    expect(within(section).getByText('Ada Lovelace')).toBeInTheDocument()
    expect(within(section).getByText('Europe/London')).toBeInTheDocument()
    expect(within(section).getAllByText('Not set')).toHaveLength(2)
  })

  it('saves the changes with the ETag and shows them', async () => {
    const user = userEvent.setup()
    let ifMatch: string | null = null
    server.use(
      http.get('/api/v1/me/person', () => HttpResponse.json(person, { headers: { ETag: '"1"' } })),
      http.put('/api/v1/me/person', async ({ request }) => {
        ifMatch = request.headers.get('If-Match')
        if (ifMatch === null) return HttpResponse.json({}, { status: 428 })
        return HttpResponse.json({ ...person, ...(await request.json() as object) }, { headers: { ETag: '"2"' } })
      }),
    )
    render(<MyDetails onSaved={vi.fn()} />)

    await user.click(await screen.findByRole('button', { name: 'Edit' }))
    const form = screen.getByRole('form', { name: 'Edit your details' })
    await user.type(within(form).getByLabelText('Given name'), 'Augusta')
    await user.click(within(form).getByRole('button', { name: 'Save' }))

    expect(await screen.findByText('Augusta')).toBeInTheDocument()
    expect(ifMatch).toBe('"1"')
    expect(screen.queryByRole('form')).not.toBeInTheDocument()
  })

  it('allows editing again with the new ETag', async () => {
    const user = userEvent.setup()
    const sent: (string | null)[] = []
    server.use(
      http.get('/api/v1/me/person', () => HttpResponse.json(person, { headers: { ETag: '"1"' } })),
      http.put('/api/v1/me/person', ({ request }) => {
        sent.push(request.headers.get('If-Match'))
        return HttpResponse.json(person, { headers: { ETag: '"2"' } })
      }),
    )
    render(<MyDetails onSaved={vi.fn()} />)

    for (let i = 0; i < 2; i++) {
      await user.click(await screen.findByRole('button', { name: 'Edit' }))
      await user.click(screen.getByRole('button', { name: 'Save' }))
      await screen.findByRole('button', { name: 'Edit' })
    }

    expect(sent).toEqual(['"1"', '"2"'])
  })

  it('sends null for an empty field', async () => {
    const user = userEvent.setup()
    let body: unknown
    server.use(
      http.get('/api/v1/me/person', () => HttpResponse.json(person, { headers: { ETag: '"1"' } })),
      http.put('/api/v1/me/person', async ({ request }) => {
        body = await request.json()
        return HttpResponse.json(person, { headers: { ETag: '"2"' } })
      }),
    )
    render(<MyDetails onSaved={vi.fn()} />)

    await user.click(await screen.findByRole('button', { name: 'Edit' }))
    await user.clear(screen.getByLabelText('Time zone'))
    await user.click(screen.getByRole('button', { name: 'Save' }))
    await screen.findByRole('button', { name: 'Edit' })

    expect(body).toEqual({ displayName: 'Ada Lovelace', familyName: 'Lovelace', givenName: null, locale: null, timeZone: null })
  })

  it('does not offer editing without an ETag', async () => {
    server.use(http.get('/api/v1/me/person', () => HttpResponse.json(person)))

    render(<MyDetails onSaved={vi.fn()} />)

    expect(await screen.findByText('Ada Lovelace')).toBeInTheDocument()
    expect(screen.queryByRole('button', { name: 'Edit' })).not.toBeInTheDocument()
  })

  it('reloads after someone else changed the person, so that the next save uses the new ETag', async () => {
    const user = userEvent.setup()
    let current = { etag: '"1"', person }
    const sent: (string | null)[] = []
    server.use(
      http.get('/api/v1/me/person', () => HttpResponse.json(current.person, { headers: { ETag: current.etag } })),
      http.put('/api/v1/me/person', ({ request }) => {
        sent.push(request.headers.get('If-Match'))
        return request.headers.get('If-Match') === current.etag
          ? HttpResponse.json(current.person, { headers: { ETag: '"4"' } })
          : HttpResponse.json({}, { status: 412 })
      }),
    )
    render(<MyDetails onSaved={vi.fn()} />)

    await user.click(await screen.findByRole('button', { name: 'Edit' }))
    current = { etag: '"3"', person: { ...person, givenName: 'Augusta' } } // changed by someone else
    await user.type(screen.getByLabelText('Locale'), 'en')
    await user.click(screen.getByRole('button', { name: 'Save' }))

    expect(await screen.findByRole('alert')).toHaveTextContent('Someone else changed this')
    expect(screen.getByLabelText('Locale')).toHaveValue('en')

    await user.click(screen.getByRole('button', { name: 'Reload' }))
    expect(await screen.findByText('Augusta')).toBeInTheDocument()
    expect(screen.queryByRole('form')).not.toBeInTheDocument()

    await user.click(screen.getByRole('button', { name: 'Edit' }))
    await user.click(screen.getByRole('button', { name: 'Save' }))
    await screen.findByRole('button', { name: 'Edit' })
    expect(sent).toEqual(['"1"', '"3"'])
  })

  const withContacts = {
    ...person,
    emailAddresses: [
      { address: 'ada@example.com', id: 'e1', isPrimary: true, isVerified: true, source: 'IdentityProvider' as const },
      { address: 'ada@home.example', id: 'e2', isPrimary: false, isVerified: false, source: 'User' as const },
    ],
  }

  it('shows the email addresses and phone numbers', async () => {
    server.use(http.get('/api/v1/me/person', () => HttpResponse.json(withContacts, { headers: { ETag: '"1"' } })))

    render(<MyDetails onSaved={vi.fn()} />)

    expect(await screen.findByText('ada@example.com, primary, verified, from your identity provider')).toBeInTheDocument()
    expect(screen.getByText('ada@home.example')).toBeInTheDocument()
    expect(screen.getByText('None')).toBeInTheDocument()
  })

  it('saves the contact details with the ETag and shows the result', async () => {
    const user = userEvent.setup()
    let ifMatch: string | null = null
    let body: unknown
    server.use(
      http.get('/api/v1/me/person', () => HttpResponse.json(withContacts, { headers: { ETag: '"1"' } })),
      http.put('/api/v1/me/person/contact-details', async ({ request }) => {
        ifMatch = request.headers.get('If-Match')
        body = await request.json()
        return HttpResponse.json({ ...withContacts, phoneNumbers: [{ id: 'p1', isPrimary: true, isVerified: false, number: '+441234', source: 'User' }] }, { headers: { ETag: '"2"' } })
      }),
    )
    render(<MyDetails onSaved={vi.fn()} />)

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
    expect(screen.queryByRole('form')).not.toBeInTheDocument()
  })

  it('does not offer editing the contact details without an ETag', async () => {
    server.use(http.get('/api/v1/me/person', () => HttpResponse.json(withContacts)))

    render(<MyDetails onSaved={vi.fn()} />)

    expect(await screen.findByText('ada@home.example')).toBeInTheDocument()
    expect(screen.queryByRole('button', { name: 'Edit contact details' })).not.toBeInTheDocument()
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
      http.get('/api/v1/me/person', () => HttpResponse.json(withContacts, { headers: { ETag: '"1"' } })),
      http.put(`/api/v1/me/person${form === 'contact' ? '/contact-details' : ''}`, () =>
        how === 'reload' ? HttpResponse.json({}, { status: 412 }) : HttpResponse.json(withContacts, { headers: { ETag: '"2"' } }),
      ),
    )
        render(<MyDetails onSaved={vi.fn()} />)

    await user.click(await screen.findByRole('button', { name: opener }))
    await user.click(screen.getByRole('button', { name: how === 'cancel' ? 'Cancel' : 'Save' }))
    if (how === 'reload') await user.click(await screen.findByRole('button', { name: 'Reload' }))

    await vi.waitFor(() => expect(screen.getByRole('button', { name: opener })).toHaveFocus())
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
      http.get('/api/v1/me/person', async () => {
        loads++
        if (loads === 1) return HttpResponse.json(old, { headers: { ETag: '"1"' } })
        await gate // the answer of Reload, which arrives after the form was opened again
        return HttpResponse.json(changed, { headers: { ETag: '"3"' } })
      }),
      http.put('/api/v1/me/person', async ({ request }) => {
        if (request.headers.get('If-Match') !== '"3"') return HttpResponse.json({}, { status: 412 })
        saved.push(await request.json())
        return HttpResponse.json(changed, { headers: { ETag: '"4"' } })
      }),
    )
    render(<MyDetails onSaved={vi.fn()} />)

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
      http.get('/api/v1/me/person', async () => {
        loads++
        if (loads === 1) return HttpResponse.json(old, { headers: { ETag: '"1"' } })
        await gate // the answer of Reload, which arrives after the form was opened again
        return HttpResponse.json(changed, { headers: { ETag: '"3"' } })
      }),
      http.put('/api/v1/me/person/contact-details', async ({ request }) => {
        if (request.headers.get('If-Match') !== '"3"') return HttpResponse.json({}, { status: 412 })
        saved.push(await request.json())
        return HttpResponse.json(changed, { headers: { ETag: '"4"' } })
      }),
    )
    render(<MyDetails onSaved={vi.fn()} />)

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
