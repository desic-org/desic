import { screen, within } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import { http, HttpResponse } from 'msw'
import { describe, expect, it } from 'vitest'
import { person, personWithContactDetails } from '../test/data'
import { renderPage } from '../test/renderPage'
import { server } from '../test/server'
import { MyDetails } from './MyDetails'

describe('MyDetails', () => {
  it('shows the details, with Not set for empty values', async () => {
    server.use(http.get('/api/v1/me/person', () => HttpResponse.json(person, { headers: { ETag: '"1"' } })))

    renderPage(<MyDetails />)

    const section = screen.getByRole('heading', { name: 'Profile' }).closest('section')!
    expect(await within(section).findByText('Ada Lovelace')).toBeInTheDocument()
    expect(within(section).getByText('Europe/London')).toBeInTheDocument()
    expect(within(section).getAllByText('Not set')).toHaveLength(2)
    expect(within(section).queryByText(/^(Created|Modified|Id|User)$/)).not.toBeInTheDocument() // only on the page of a person
  })

  it('shows the email addresses and phone numbers', async () => {
    const phoneNumbers = [{ id: 'p1', isPrimary: true, isVerified: false, number: '+442079460958', source: 'User' }]
    server.use(http.get('/api/v1/me/person', () => HttpResponse.json({ ...personWithContactDetails, phoneNumbers }, { headers: { ETag: '"1"' } })))

    renderPage(<MyDetails />)

    const emailTable = within(await screen.findByRole('table', { name: 'Email addresses' }))
    expect(emailTable.getByRole('row', { name: 'ada@example.com Yes Yes Identity provider' })).toBeInTheDocument()
    expect(emailTable.getByRole('row', { name: 'ada@home.example No No Entered here' })).toBeInTheDocument()
    const phoneTable = within(screen.getByRole('table', { name: 'Phone numbers' }))
    expect(phoneTable.getByRole('columnheader', { name: 'Phone number' })).toBeInTheDocument()
    expect(phoneTable.getByRole('row', { name: '+44 20 7946 0958 Yes No Entered here' })).toBeInTheDocument()
    expect(screen.queryByText('None')).not.toBeInTheDocument()
  })

  it('copies an email address, and a phone number as it is shown', async () => {
    const user = userEvent.setup()
    const phoneNumbers = [{ id: 'p1', isPrimary: true, isVerified: false, number: '+442079460958', source: 'User' }]
    server.use(http.get('/api/v1/me/person', () => HttpResponse.json({ ...personWithContactDetails, phoneNumbers }, { headers: { ETag: '"1"' } })))
    renderPage(<MyDetails />)

    await user.click(await screen.findByRole('button', { name: 'Copy ada@home.example' }))
    expect(await navigator.clipboard.readText()).toBe('ada@home.example')

    await user.click(screen.getByRole('button', { name: 'Copy +44 20 7946 0958' }))
    expect(await navigator.clipboard.readText()).toBe('+44 20 7946 0958')
  })

  it('links to the pages to edit the details and the contact details', async () => {
    server.use(http.get('/api/v1/me/person', () => HttpResponse.json(person, { headers: { ETag: '"1"' } })))

    renderPage(<MyDetails />)

    expect(await screen.findByRole('link', { name: 'Edit' })).toHaveAttribute('href', '/profile/edit')
    expect(screen.getByRole('link', { name: 'Edit contact details' })).toHaveAttribute('href', '/profile/contact-details/edit')
  })

  it('does not offer editing without an ETag', async () => {
    server.use(http.get('/api/v1/me/person', () => HttpResponse.json(person)))

    renderPage(<MyDetails />)

    expect(await screen.findByText('Ada Lovelace')).toBeInTheDocument()
    expect(screen.queryByRole('link', { name: 'Edit' })).not.toBeInTheDocument()
    expect(screen.queryByRole('link', { name: 'Edit contact details' })).not.toBeInTheDocument()
  })
})
