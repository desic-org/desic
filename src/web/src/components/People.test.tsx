import { screen } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import { http, HttpResponse } from 'msw'
import { describe, expect, it, vi } from 'vitest'
import { getPeople, pageProps } from '../test/data'
import { go, renderPage } from '../test/renderPage'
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
    expect(screen.queryByRole('link', { name: 'Add' }) !== null).toBe(offered)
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

  it('sorts with "Sort by" like the headers, and the button changes the direction and its name', async () => {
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
    expect(screen.getByRole('combobox', { name: 'Sort by' })).toHaveValue('DisplayName')
    expect(screen.getAllByRole('option').map((option) => option.textContent)).toEqual(['Name', 'Given name', 'Family name', 'Created']) // only what can be sorted

    await user.selectOptions(screen.getByRole('combobox', { name: 'Sort by' }), 'Family name')

    expect(await screen.findByRole('link', { name: 'Sorted by FamilyName true' })).toBeInTheDocument()
    expect(window.location.search).toBe('?sort=FamilyName')
    expect(screen.getByRole('combobox', { name: 'Sort by' })).toHaveValue('FamilyName')
    expect(screen.getByRole('table', { name: 'Sorted by Family name (ascending)' })).toBeInTheDocument()

    await user.click(screen.getByRole('button', { name: 'Ascending, change to descending' }))

    expect(await screen.findByRole('link', { name: 'Sorted by FamilyName false' })).toBeInTheDocument()
    expect(screen.getByRole('button', { name: 'Descending, change to ascending' })).toHaveTextContent('Descending')
    expect(screen.getByRole('combobox', { name: 'Sort by' })).toHaveValue('FamilyName')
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
    expect(window.location.search).toBe('?nameContains=Zo%C3%AB')
  })

  it('shows the list of the address, with its search text in the search box', async () => {
    let query = new URLSearchParams()
    server.use(
      http.get('/api/v1/people', ({ request }) => {
        query = new URL(request.url).searchParams
        return HttpResponse.json(getPeople(request, 30))
      }),
    )

    renderPage(<People {...pageProps(['people.read'])} />, '/people?nameContains=Ada&sort=-CreatedOn&page=2')

    expect(await screen.findByText('11-20 of 30')).toBeInTheDocument()
    expect(screen.getByRole('searchbox', { name: 'Name contains' })).toHaveValue('Ada')
    expect(screen.getByRole('table', { name: 'Sorted by Created (descending)' })).toBeInTheDocument()
    expect([query.get('NameContains'), query.get('OrderBy'), query.get('Asc'), query.get('StartIndex')]).toEqual(['Ada', 'CreatedOn', 'false', '10'])
  })

  it('puts search, order and page in the address, and shows the previous list again when going back', async () => {
    const user = userEvent.setup()
    const searches: (string | null)[] = []
    server.use(
      http.get('/api/v1/people', ({ request }) => {
        const name = new URL(request.url).searchParams.get('NameContains')
        searches.push(name)
        return HttpResponse.json(getPeople(request, name ? 11 : 12))
      }),
    )
    renderPage(<People {...pageProps(['people.read'])} />, '/people')
    await user.click(await screen.findByRole('button', { name: 'Given name' }))
    await user.click(screen.getByRole('button', { name: 'Next' }))
    expect(await screen.findByText('11-12 of 12')).toBeInTheDocument()
    await user.type(screen.getByRole('searchbox'), 'Zoë{Enter}')
    expect(await screen.findByText('1-10 of 11')).toBeInTheDocument()
    expect(window.location.search).toBe('?nameContains=Zo%C3%AB&sort=GivenName')

    await go('back')

    expect(await screen.findByText('11-12 of 12')).toBeInTheDocument()
    expect(window.location.search).toBe('?sort=GivenName&page=2')
    expect(screen.getByRole('searchbox')).toHaveValue('')
    expect(screen.getByRole('columnheader', { name: 'Given name' })).toHaveAttribute('aria-sort', 'ascending')
    expect(searches.at(-1)).toBeNull()

    await go('forward')

    expect(await screen.findByText('1-10 of 11')).toBeInTheDocument()
    expect(screen.getByRole('searchbox')).toHaveValue('Zoë')
  })

  it('does not change the address while a search text is typed', async () => {
    const user = userEvent.setup()
    server.use(http.get('/api/v1/people', ({ request }) => HttpResponse.json(getPeople(request, 12))))
    renderPage(<People {...pageProps(['people.read'])} />, '/people?nameContains=Ada')
    await screen.findByText('1-10 of 12')

    await user.clear(screen.getByRole('searchbox'))
    await user.type(screen.getByRole('searchbox'), 'Grace')

    expect(window.location.search).toBe('?nameContains=Ada')
  })

  it('does not add a step to the back button when the same text is searched again', async () => {
    const user = userEvent.setup()
    server.use(http.get('/api/v1/people', ({ request }) => HttpResponse.json(getPeople(request, 12))))
    renderPage(<People {...pageProps(['people.read'])} />, '/people')
    await screen.findByText('1-10 of 12')

    await user.type(screen.getByRole('searchbox'), 'Ada{Enter}')
    await user.click(screen.getByRole('button', { name: 'Search' }))
    await go('back')

    expect(window.location.search).toBe('')
    expect(screen.getByRole('searchbox')).toHaveValue('')
  })

  it.each([
    [12, '11-12 of 12', '?page=2'],
    [10, '1-10 of 10', ''],
    [0, 'No people found', ''],
  ])('goes to the last page when the page is past the end of the %i people', async (total, status, search) => {
    server.use(http.get('/api/v1/people', ({ request }) => HttpResponse.json(getPeople(request, total))))

    renderPage(<People {...pageProps(['people.read'])} />, '/people?page=3')

    expect(await screen.findByText(status)).toBeInTheDocument()
    expect(window.location.search).toBe(search)
    expect(screen.getByRole('button', { name: 'Next' })).toBeDisabled()
  })

  it('says nothing about the people while the last page is loaded after a page past the end', async () => {
    let release = () => {}
    const gate = new Promise<void>((resolve) => (release = resolve))
    server.use(
      http.get('/api/v1/people', async ({ request }) => {
        if (new URL(request.url).searchParams.get('StartIndex') === '0') await gate
        return HttpResponse.json(getPeople(request, 10))
      }),
    )

    renderPage(<People {...pageProps(['people.read'])} />, '/people?page=2')

    await vi.waitFor(() => expect(window.location.search).toBe(''))
    expect(screen.getByRole('status')).toBeEmptyDOMElement()
    release()
    expect(await screen.findByText('1-10 of 10')).toBeInTheDocument()
  })

  it('replaces the page past the end, so that going back does not show it again', async () => {
    server.use(http.get('/api/v1/people', ({ request }) => HttpResponse.json(getPeople(request, 12))))
    renderPage(<People {...pageProps(['people.read'])} />, '/people')
    await screen.findByText('1-10 of 12')
    window.history.pushState(null, '', '/people?page=3')
    await go('back')
    await go('forward')
    expect(await screen.findByText('11-12 of 12')).toBeInTheDocument()

    await go('back')

    expect(await screen.findByText('1-10 of 12')).toBeInTheDocument()
    expect(window.location.search).toBe('')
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
