import { screen, within } from '@testing-library/react'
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
  })

  it('shows the email addresses and phone numbers', async () => {
    server.use(http.get('/api/v1/me/person', () => HttpResponse.json(personWithContactDetails, { headers: { ETag: '"1"' } })))

    renderPage(<MyDetails />)

    expect(await screen.findByText('ada@example.com, primary, verified, from your identity provider')).toBeInTheDocument()
    expect(screen.getByText('ada@home.example')).toBeInTheDocument()
    expect(screen.getByText('None')).toBeInTheDocument()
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
