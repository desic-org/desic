import { screen, within } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import { http, HttpResponse } from 'msw'
import { describe, expect, it } from 'vitest'
import { pageProps, person, personWithContactDetails } from '../test/data'
import { renderPage } from '../test/renderPage'
import { server } from '../test/server'
import { Profile } from './Profile'

// the username above the other values, and "Access" and "Preferences" next to the other link of their row
function expectAccount({ labels, links }: { labels: string[]; links: string[] }) {
  expect(screen.getAllByRole('term').map((x) => x.textContent)).toEqual(labels)
  expect(screen.getAllByRole('definition')[0]).toHaveTextContent('ada.lovelace')
  const access = screen.getByRole('link', { name: 'Access' })
  expect(access).toHaveAttribute('href', '/profile/access')
  expect(screen.getByRole('link', { name: 'Preferences' })).toHaveAttribute('href', '/profile/preferences')
  expect(within(access.parentElement!).getAllByRole('link').map((x) => x.textContent)).toEqual(links)
}

describe('Profile', () => {
  it('shows the details, with Not set for empty values', async () => {
    server.use(http.get('/api/v1/me/person', () => HttpResponse.json(person, { headers: { ETag: '"1"' } })))

    renderPage(<Profile {...pageProps()} />)

    const section = screen.getByRole('heading', { name: 'Profile' }).closest('section')!
    expect(await within(section).findByText('Ada Lovelace')).toBeInTheDocument()
    expect(within(section).getByText('Europe/London')).toBeInTheDocument()
    expect(within(section).getAllByText('Not set')).toHaveLength(2)
    expect(within(section).queryByText(/^(Created|Modified|Id|User)$/)).not.toBeInTheDocument() // only on the page of a person
  })

  it('shows the email addresses and phone numbers', async () => {
    const phoneNumbers = [{ id: 'p1', isPrimary: true, isVerified: false, number: '+442079460958', source: 'User' }]
    server.use(http.get('/api/v1/me/person', () => HttpResponse.json({ ...personWithContactDetails, phoneNumbers }, { headers: { ETag: '"1"' } })))

    renderPage(<Profile {...pageProps()} />)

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
    renderPage(<Profile {...pageProps()} />)

    await user.click(await screen.findByRole('button', { name: 'Copy ada@home.example' }))
    expect(await navigator.clipboard.readText()).toBe('ada@home.example')

    await user.click(screen.getByRole('button', { name: 'Copy +44 20 7946 0958' }))
    expect(await navigator.clipboard.readText()).toBe('+44 20 7946 0958')
  })

  it('links to the pages to edit the details and the contact details', async () => {
    server.use(http.get('/api/v1/me/person', () => HttpResponse.json(person, { headers: { ETag: '"1"' } })))

    renderPage(<Profile {...pageProps()} />)

    expect(await screen.findByRole('link', { name: 'Edit' })).toHaveAttribute('href', '/profile/edit')
    expect(screen.getByRole('link', { name: 'Edit contact details' })).toHaveAttribute('href', '/profile/contact-details/edit')
  })

  it('starts with the username, and has links to the own access and preferences next to Edit', async () => {
    server.use(http.get('/api/v1/me/person', () => HttpResponse.json(person, { headers: { ETag: '"1"' } })))

    renderPage(<Profile {...pageProps()} />)

    expect(await screen.findByText('Ada Lovelace')).toBeInTheDocument()
    expectAccount({ labels: ['Username', 'Display name', 'Given name', 'Family name', 'Locale', 'Time zone'], links: ['Edit', 'Access', 'Preferences'] })
  })

  it('has the username and the links to the own access and preferences also when the details can not be loaded', async () => {
    server.use(http.get('/api/v1/me/person', () => HttpResponse.json({ detail: 'No details today' }, { status: 500 })))

    renderPage(<Profile {...pageProps()} />)

    expect(await screen.findByRole('alert')).toHaveTextContent('No details today')
    expectAccount({ labels: ['Username'], links: ['Access', 'Preferences'] })
  })

  it('does not offer editing without an ETag', async () => {
    server.use(http.get('/api/v1/me/person', () => HttpResponse.json(person)))

    renderPage(<Profile {...pageProps()} />)

    expect(await screen.findByText('Ada Lovelace')).toBeInTheDocument()
    expect(screen.queryByRole('link', { name: 'Edit' })).not.toBeInTheDocument()
    expect(screen.queryByRole('link', { name: 'Edit contact details' })).not.toBeInTheDocument()
    expectAccount({ labels: ['Username', 'Display name', 'Given name', 'Family name', 'Locale', 'Time zone'], links: ['Access', 'Preferences'] })
  })
})
