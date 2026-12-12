import { screen } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import { http, HttpResponse } from 'msw'
import { describe, expect, it, vi } from 'vitest'
import { getPeople, pageProps } from '../test/data'
import { renderPage } from '../test/renderPage'
import { server } from '../test/server'
import { People } from './People'

describe('People', () => {
  it('shows the names, and whether the person belongs to a user', async () => {
    server.use(
      http.get('/api/v1/people', () =>
        HttpResponse.json({
          items: [
            { createdOn: '2026-01-01T10:00:00Z', displayName: 'Ada Lovelace', familyName: 'Lovelace', givenName: 'Ada', id: '1', userId: '9' },
            { createdOn: '2026-01-01T10:00:00Z', id: '2' },
            { createdOn: '2026-01-01T10:00:00Z', familyName: 'Hopper', givenName: 'Grace', id: '3' },
          ],
          startIndex: 0,
          totalCount: 3,
        }),
      ),
    )

    renderPage(<People {...pageProps(['people.read'])} />)

    expect(await screen.findByRole('row', { name: /^Ada Lovelace Ada Lovelace .* Yes$/ })).toBeInTheDocument()
    expect(screen.getByRole('row', { name: /^Unnamed person .* No$/ })).toBeInTheDocument()
    expect(screen.getByRole('link', { name: 'Grace Hopper' })).toBeInTheDocument() // without a display name
  })

  it('links to the person', async () => {
    server.use(http.get('/api/v1/people', ({ request }) => HttpResponse.json(getPeople(request, 2))))
    renderPage(<People {...pageProps(['people.read'])} />)

    expect(await screen.findByRole('link', { name: 'Person 2' })).toHaveAttribute('href', '/people/2')
  })

  it.each([
    [['people.read'], false],
    [['people.read', 'people.create'], true],
  ])('offers to add a person only with people.create (%j)', async (permissions, offered) => {
    server.use(http.get('/api/v1/people', ({ request }) => HttpResponse.json(getPeople(request, 1))))
    renderPage(<People {...pageProps(permissions)} />)

    await screen.findByRole('link', { name: 'Person 1' })
    expect(screen.queryByRole('button', { name: 'Add person' }) !== null).toBe(offered)
  })

  it('goes to the next and previous page', async () => {
    const user = userEvent.setup()
    server.use(http.get('/api/v1/people', ({ request }) => HttpResponse.json(getPeople(request, 12))))
    renderPage(<People {...pageProps(['people.read'])} />)

    expect(await screen.findByText('1-10 of 12')).toBeInTheDocument()
    expect(screen.getByRole('button', { name: 'Previous' })).toBeDisabled()

    await user.click(screen.getByRole('button', { name: 'Next' }))

    expect(await screen.findByText('11-12 of 12')).toBeInTheDocument()
    expect(screen.getByRole('link', { name: 'Person 12' })).toBeInTheDocument()
    expect(screen.getByRole('button', { name: 'Next' })).toBeDisabled()

    await user.click(screen.getByRole('button', { name: 'Previous' }))

    expect(await screen.findByText('1-10 of 12')).toBeInTheDocument()
  })

  it('sorts by the clicked column, and in the other direction when it is clicked again', async () => {
    const user = userEvent.setup()
    server.use(
      http.get('/api/v1/people', ({ request }) => {
        const query = new URL(request.url).searchParams
        const displayName = `Sorted by ${query.getAll('OrderBy').join()} ${query.getAll('Asc').join()}`
        return HttpResponse.json({ items: [{ createdOn: '2026-01-01T10:00:00Z', displayName, id: '1' }], startIndex: 0, totalCount: 1 })
      }),
    )
    renderPage(<People {...pageProps(['people.read'])} />)

    expect(await screen.findByRole('link', { name: 'Sorted by DisplayName true' })).toBeInTheDocument()
    expect(screen.getByRole('columnheader', { name: 'Name' })).toHaveAttribute('aria-sort', 'ascending')
    expect(screen.getByRole('table', { name: 'Sorted by Name (ascending)' })).toBeInTheDocument()

    await user.click(screen.getByRole('button', { name: 'Family name' }))

    expect(await screen.findByRole('link', { name: 'Sorted by FamilyName true' })).toBeInTheDocument()
    expect(screen.getByRole('columnheader', { name: 'Family name' })).toHaveAttribute('aria-sort', 'ascending')
    expect(screen.getByRole('columnheader', { name: 'Name' })).not.toHaveAttribute('aria-sort')

    await user.click(screen.getByRole('button', { name: 'Family name' }))

    expect(await screen.findByRole('link', { name: 'Sorted by FamilyName false' })).toBeInTheDocument()
    expect(screen.getByRole('table', { name: 'Sorted by Family name (descending)' })).toBeInTheDocument()

    await user.click(screen.getByRole('button', { name: 'Created' }))

    expect(await screen.findByRole('link', { name: 'Sorted by CreatedOn true' })).toBeInTheDocument()
  })

  it('goes back to the first page when the order changes', async () => {
    const user = userEvent.setup()
    server.use(http.get('/api/v1/people', ({ request }) => HttpResponse.json(getPeople(request, 12))))
    renderPage(<People {...pageProps(['people.read'])} />)
    await user.click(await screen.findByRole('button', { name: 'Next' }))
    expect(await screen.findByText('11-12 of 12')).toBeInTheDocument()

    await user.click(screen.getByRole('button', { name: 'Given name' }))

    expect(await screen.findByText('1-10 of 12')).toBeInTheDocument()
  })

  it('searches by name when the form is submitted, starting at the first page', async () => {
    const user = userEvent.setup()
    const searches: (string | null)[] = []
    server.use(
      http.get('/api/v1/people', ({ request }) => {
        const name = new URL(request.url).searchParams.get('NameContains')
        searches.push(name)
        return HttpResponse.json(getPeople(request, name ? 11 : 12))
      }),
    )
    renderPage(<People {...pageProps(['people.read'])} />)
    await user.click(await screen.findByRole('button', { name: 'Next' }))
    expect(await screen.findByText('11-12 of 12')).toBeInTheDocument()

    const search = screen.getByRole('search', { name: 'Search people' })
    await user.type(screen.getByRole('searchbox', { name: 'Name contains' }), ' Zoë ')
    await user.click(screen.getByRole('button', { name: 'Search' }))

    expect(search).toBeInTheDocument()
    expect(await screen.findByText('1-10 of 11')).toBeInTheDocument()
    expect(searches).toEqual([null, null, 'Zoë'])
  })

  it('sends text that is not ascii url encoded', async () => {
    const user = userEvent.setup()
    let url = ''
    server.use(
      http.get('/api/v1/people', ({ request }) => {
        url = request.url
        return HttpResponse.json(getPeople(request, 1))
      }),
    )
    renderPage(<People {...pageProps(['people.read'])} />)

    await user.type(await screen.findByRole('searchbox'), 'Zoë Ørsted{Enter}')

    await vi.waitFor(() => expect(url).toContain('NameContains=Zo%C3%AB+%C3%98rsted'))
  })

  it('says so when no people are found', async () => {
    const user = userEvent.setup()
    server.use(
      http.get('/api/v1/people', ({ request }) => HttpResponse.json(getPeople(request, new URL(request.url).searchParams.has('NameContains') ? 0 : 12))),
    )
    renderPage(<People {...pageProps(['people.read'])} />)

    await user.type(await screen.findByRole('searchbox'), 'Atlantis{Enter}')

    expect(await screen.findByText('No people found')).toHaveRole('status')
    expect(screen.getByRole('button', { name: 'Previous' })).toBeDisabled()
    expect(screen.getByRole('button', { name: 'Next' })).toBeDisabled()
  })

  it('says so when there are no people', async () => {
    server.use(http.get('/api/v1/people', () => HttpResponse.json({ items: [], startIndex: 0, totalCount: 0 })))

    renderPage(<People {...pageProps(['people.read'])} />)

    expect(await screen.findByText('No people found')).toBeInTheDocument()
  })

  it('can try again when the list could not be loaded', async () => {
    const user = userEvent.setup()
    let available = false
    server.use(
      http.get('/api/v1/people', ({ request }) => (available ? HttpResponse.json(getPeople(request, 1)) : HttpResponse.json({ title: 'Unavailable' }, { status: 503 }))),
    )
    renderPage(<People {...pageProps(['people.read'])} />)

    expect(await screen.findByRole('alert')).toHaveTextContent('Unavailable')
    available = true
    await user.click(screen.getByRole('button', { name: 'Try again' }))

    expect(await screen.findByRole('link', { name: 'Person 1' })).toBeInTheDocument()
    expect(screen.queryByRole('alert')).not.toBeInTheDocument()
  })
})
