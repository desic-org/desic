import { screen, waitFor, within } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import { http, HttpResponse } from 'msw'
import { describe, expect, it } from 'vitest'
import { getCountries } from '../test/data'
import { go, renderPage } from '../test/renderPage'
import { server } from '../test/server'
import { Countries } from './Countries'

describe('Countries', () => {
  it('shows the codes the way ISO 3166 writes them', async () => {
    const afghanistan = { alpha2: 'af', alpha3: 'afg', id: '1', isoId: 4, name: 'Afghanistan' }
    server.use(http.get('/api/v1/iso3166-countries', () => HttpResponse.json({ items: [afghanistan], startIndex: 0, totalCount: 1 })))

    renderPage(<Countries />)

    expect(await screen.findByRole('row', { name: 'Afghanistan AF AFG 004' })).toBeInTheDocument()
  })

  it('says how it is sorted', async () => {
    const user = userEvent.setup()
    server.use(http.get('/api/v1/iso3166-countries', ({ request }) => HttpResponse.json(getCountries(request, 1))))
    renderPage(<Countries />)

    expect(await screen.findByRole('table', { name: 'Sorted by Name (ascending)' })).toBeInTheDocument()

    await user.click(screen.getByRole('button', { name: 'Alpha-3' }))

    expect(await screen.findByRole('table', { name: 'Sorted by Alpha-3 (ascending)' })).toBeInTheDocument()
  })

  it('stays a table: no "Sort by", and the headers sort', async () => {
    server.use(http.get('/api/v1/iso3166-countries', ({ request }) => HttpResponse.json(getCountries(request, 1))))
    renderPage(<Countries />)

    expect(await screen.findByRole('table', { name: 'Sorted by Name (ascending)' })).toBeInTheDocument()
    expect(screen.queryByRole('combobox', { name: 'Sort by' })).not.toBeInTheDocument()
    expect(screen.queryByText('Sort by')).not.toBeInTheDocument()
    expect(screen.getByRole('button', { name: 'Alpha-3' })).toBeInTheDocument()
  })

  it('shows another number of items, from the page with the item that was the first one, and goes back to the earlier number', async () => {
    const user = userEvent.setup()
    const saved: unknown[] = []
    server.use(
      http.get('/api/v1/iso3166-countries', ({ request }) => HttpResponse.json(getCountries(request, 120))),
      http.put('/api/v1/me/preferences/lists/iso3166-countries', async ({ request }) => {
        saved.push(await request.json())
        return new HttpResponse(null, { status: 204 })
      }),
    )
    renderPage(<Countries />, '/countries?page=4')
    expect(await screen.findByText('31-40 of 120')).toBeInTheDocument()
    const size = screen.getByRole('combobox', { name: 'Per page' })
    expect(within(size).getAllByRole('option').map((x) => x.textContent)).toEqual(['10', '25', '50', '100'])
    expect(size).toHaveValue('10')

    await user.selectOptions(size, '25')

    expect(await screen.findByText('26-50 of 120')).toBeInTheDocument()
    expect(window.location.search).toBe('?pageSize=25&page=2')
    expect(size).toHaveFocus()

    await user.selectOptions(size, '100')

    expect(await screen.findByText('1-100 of 120')).toBeInTheDocument()
    expect(window.location.search).toBe('') // it is saved for this list
    await waitFor(() => expect(saved.at(-1)).toEqual({ addedColumns: [], hiddenColumns: [], pageSize: 100 }))

    await user.click(screen.getByRole('button', { name: 'Next' }))

    expect(await screen.findByText('101-120 of 120')).toBeInTheDocument()
    expect(window.location.search).toBe('?pageSize=100&page=2')

    await go('back')
    await go('back')

    expect(await screen.findByText('26-50 of 120')).toBeInTheDocument()
    expect(size).toHaveValue('25')
  })

  it('goes to the next and previous page', async () => {
    const user = userEvent.setup()
    server.use(http.get('/api/v1/iso3166-countries', ({ request }) => HttpResponse.json(getCountries(request, 12))))
    renderPage(<Countries />)

    expect(await screen.findByText('1-10 of 12')).toBeInTheDocument()
    expect(screen.getByRole('button', { name: 'Previous' })).toBeDisabled()

    await user.click(screen.getByRole('button', { name: 'Next' }))

    expect(await screen.findByText('11-12 of 12')).toBeInTheDocument()
    expect(screen.getByRole('cell', { name: 'Country 12' })).toBeInTheDocument()
    expect(screen.getByRole('button', { name: 'Next' })).toBeDisabled()

    await user.click(screen.getByRole('button', { name: 'Previous' }))

    expect(await screen.findByText('1-10 of 12')).toBeInTheDocument()
  })

  it('sorts by the clicked column, and in the other direction when it is clicked again', async () => {
    const user = userEvent.setup()
    server.use(
      http.get('/api/v1/iso3166-countries', ({ request }) => {
        const query = new URL(request.url).searchParams
        const name = `Sorted by ${query.getAll('OrderBy').join()} ${query.getAll('Asc').join()}`
        return HttpResponse.json({ items: [{ alpha2: 'aa', alpha3: 'aaa', id: '1', isoId: 1, name }], startIndex: 0, totalCount: 1 })
      }),
    )
    renderPage(<Countries />)

    expect(await screen.findByRole('cell', { name: 'Sorted by Name true' })).toBeInTheDocument()
    expect(screen.getByRole('columnheader', { name: 'Name' })).toHaveAttribute('aria-sort', 'ascending')

    await user.click(screen.getByRole('button', { name: 'Number' }))

    expect(await screen.findByRole('cell', { name: 'Sorted by IsoId true' })).toBeInTheDocument()
    expect(screen.getByRole('columnheader', { name: 'Number' })).toHaveAttribute('aria-sort', 'ascending')
    expect(screen.getByRole('columnheader', { name: 'Name' })).not.toHaveAttribute('aria-sort')

    await user.click(screen.getByRole('button', { name: 'Number' }))

    expect(await screen.findByRole('cell', { name: 'Sorted by IsoId false' })).toBeInTheDocument()
    expect(screen.getByRole('columnheader', { name: 'Number' })).toHaveAttribute('aria-sort', 'descending')

    await user.click(screen.getByRole('button', { name: 'Alpha-2' }))

    expect(await screen.findByRole('cell', { name: 'Sorted by Alpha2 true' })).toBeInTheDocument()
  })

  it('goes back to the first page when the order changes', async () => {
    const user = userEvent.setup()
    server.use(http.get('/api/v1/iso3166-countries', ({ request }) => HttpResponse.json(getCountries(request, 12))))
    renderPage(<Countries />)
    await user.click(await screen.findByRole('button', { name: 'Next' }))
    expect(await screen.findByText('11-12 of 12')).toBeInTheDocument()

    await user.click(screen.getByRole('button', { name: 'Name' }))

    expect(await screen.findByText('1-10 of 12')).toBeInTheDocument()
  })

  it('filters by name, starting at the first page', async () => {
    const user = userEvent.setup()
    const names: (string | null)[] = []
    server.use(
      http.get('/api/v1/iso3166-countries', ({ request }) => {
        const name = new URL(request.url).searchParams.get('NameContains')
        names.push(name)
        return HttpResponse.json(getCountries(request, name ? 11 : 12))
      }),
    )
    renderPage(<Countries />)
    await user.click(await screen.findByRole('button', { name: 'Next' }))
    expect(await screen.findByText('11-12 of 12')).toBeInTheDocument()

    await user.click(screen.getByRole('button', { name: 'Filter' }))
    await user.type(screen.getByRole('searchbox', { name: 'Name contains' }), ' land ')
    await user.click(screen.getByRole('button', { name: 'Apply' }))

    expect(await screen.findByText('1-10 of 11')).toBeInTheDocument()

    await user.click(screen.getByRole('button', { name: 'Next' }))

    expect(await screen.findByText('11-11 of 11')).toBeInTheDocument()

    await user.click(screen.getByRole('button', { name: 'Remove filter Name contains: land' }))

    expect(await screen.findByText('1-10 of 12')).toBeInTheDocument()
    expect(names).toEqual([null, null, 'land', 'land', null]) // nothing was requested while typing
  })

  it.each([
    ['Name contains', 'searchbox', 'land', 'NameContains', 'land'],
    ['Alpha-2', 'searchbox', 'NL', 'Alpha2', 'NL'],
    ['Alpha-3', 'searchbox', 'NLD', 'Alpha3', 'NLD'],
    ['Number', 'spinbutton', '036', 'IsoId', '36'],
  ])('filters by %s', async (label, role, text, parameter, value) => {
    const user = userEvent.setup()
    let query = new URLSearchParams()
    server.use(
      http.get('/api/v1/iso3166-countries', ({ request }) => {
        query = new URL(request.url).searchParams
        return HttpResponse.json(getCountries(request, query.has(parameter) ? 1 : 12))
      }),
    )
    renderPage(<Countries />)
    await screen.findByText('1-10 of 12')

    await user.click(screen.getByRole('button', { name: 'Filter' }))
    await user.selectOptions(screen.getByRole('combobox', { name: 'Filter by' }), label)
    await user.type(screen.getByRole(role, { name: label }), `${text}{Enter}`)

    expect(await screen.findByText('1-1 of 1')).toBeInTheDocument()
    expect(query.get(parameter)).toBe(value)
    expect(screen.getByText(`${label}: ${value}`)).toBeInTheDocument()
  })

  it.each([
    ['1e2', '100'],
    ['1.0', '1'],
    ['00000000036', '36'],
    ['0', '0'],
    ['-1', '5'], // the browser refuses the rest, and the list stays as it is
    ['1.5', '5'],
    ['1000000000', '5'],
  ])('filters by the number %s as %s', async (text, expected) => {
    const user = userEvent.setup()
    server.use(http.get('/api/v1/iso3166-countries', ({ request }) => HttpResponse.json(getCountries(request, 1))))
    renderPage(<Countries />, '/countries?isoId=5')
    await user.click(await screen.findByRole('button', { name: 'Filter, 1 active' }))
    await user.selectOptions(screen.getByRole('combobox', { name: 'Filter by' }), 'Number')

    await user.clear(screen.getByRole('spinbutton', { name: 'Number' }))
    await user.type(screen.getByRole('spinbutton', { name: 'Number' }), `${text}{Enter}`)

    expect(window.location.search).toBe(`?isoId=${expected}`)
  })

  it('forgets what was typed for a filter when another one is chosen', async () => {
    const user = userEvent.setup()
    server.use(http.get('/api/v1/iso3166-countries', ({ request }) => HttpResponse.json(getCountries(request, 1))))
    renderPage(<Countries />)
    await user.click(await screen.findByRole('button', { name: 'Filter' }))
    await user.keyboard('land')

    await user.selectOptions(screen.getByRole('combobox', { name: 'Filter by' }), 'Alpha-2')

    expect(screen.getByRole('searchbox', { name: 'Alpha-2' })).toHaveValue('')
  })

  it('names its filter panel, since people have one too', async () => {
    const user = userEvent.setup()
    server.use(http.get('/api/v1/iso3166-countries', ({ request }) => HttpResponse.json(getCountries(request, 1))))
    renderPage(<Countries />)

    await user.click(await screen.findByRole('button', { name: 'Filter' }))

    expect(screen.getByRole('search', { name: 'Filter countries' })).toBeInTheDocument()
  })

  it('says so when no countries match the filters, instead of the table and the page buttons', async () => {
    const user = userEvent.setup()
    server.use(
      http.get('/api/v1/iso3166-countries', ({ request }) =>
        HttpResponse.json(getCountries(request, new URL(request.url).searchParams.has('NameContains') ? 0 : 12)),
      ),
    )
    renderPage(<Countries />)

    await user.click(await screen.findByRole('button', { name: 'Filter' }))
    await user.keyboard('Atlantis{Enter}')

    expect(await screen.findByText('No countries match your filters')).toHaveRole('status')
    expect(screen.queryByRole('table')).not.toBeInTheDocument()
    expect(screen.queryByRole('button', { name: 'Previous' })).not.toBeInTheDocument()
    expect(screen.queryByRole('button', { name: 'Next' })).not.toBeInTheDocument()
  })

  it('ignores the response of a page that was skipped', async () => {
    const user = userEvent.setup()
    let sendSkipped = () => {}
    const skipped = new Promise<void>((resolve) => (sendSkipped = resolve))
    server.use(
      http.get('/api/v1/iso3166-countries', async ({ request }) => {
        const countries = getCountries(request, 30)
        if (countries.startIndex === 10) await skipped
        return HttpResponse.json(countries)
      }),
    )
    renderPage(<Countries />)

    await user.dblClick(await screen.findByRole('button', { name: 'Next' }))
    expect(await screen.findByText('21-30 of 30')).toBeInTheDocument()
    sendSkipped()
    await new Promise((resolve) => setTimeout(resolve, 50)) // long enough for the response to arrive

    expect(screen.getByText('21-30 of 30')).toBeInTheDocument()
  })

  it('can try again or go back when a page could not be loaded', async () => {
    const user = userEvent.setup()
    let available = false
    server.use(
      http.get('/api/v1/iso3166-countries', ({ request }) => {
        const countries = getCountries(request, 12)
        return available || countries.startIndex === 0 ? HttpResponse.json(countries) : HttpResponse.json({ title: 'Unavailable' }, { status: 503 })
      }),
    )
    renderPage(<Countries />)

    await user.click(await screen.findByRole('button', { name: 'Next' }))

    expect(await screen.findByRole('alert')).toHaveTextContent('Unavailable')
    expect(screen.queryByRole('table')).not.toBeInTheDocument()

    await user.click(screen.getByRole('button', { name: 'Previous' }))

    expect(await screen.findByText('1-10 of 12')).toBeInTheDocument()
    expect(screen.queryByRole('alert')).not.toBeInTheDocument()

    await user.click(screen.getByRole('button', { name: 'Next' }))
    const tryAgain = await screen.findByRole('button', { name: 'Try again' })
    available = true
    await user.click(tryAgain)

    expect(await screen.findByText('11-12 of 12')).toBeInTheDocument()
    expect(screen.queryByRole('alert')).not.toBeInTheDocument()
  })

  it.each([
    ['/countries', '/bff/login?returnUrl=%2Fcountries'],
    ['/countries?x=1&signin=failed', '/bff/login?returnUrl=%2Fcountries%3Fx%3D1'],
  ])('offers to sign in again at %s when the session has ended', async (address, link) => {
    server.use(http.get('/api/v1/iso3166-countries', () => HttpResponse.json({}, { status: 401 })))

    renderPage(<Countries />, address)

    expect(await screen.findByRole('alert')).toHaveTextContent('Your session has ended')
    expect(screen.getByRole('link', { name: 'Sign in again' })).toHaveAttribute('href', link)
    expect(screen.queryByRole('button', { name: 'Try again' })).not.toBeInTheDocument()
  })

  it('shows the list of the address, and the previous list again when going back', async () => {
    const user = userEvent.setup()
    let query = new URLSearchParams()
    server.use(
      http.get('/api/v1/iso3166-countries', ({ request }) => {
        query = new URL(request.url).searchParams
        return HttpResponse.json(getCountries(request, 30))
      }),
    )
    renderPage(<Countries />, '/countries?nameContains=land&sort=-IsoId&page=2')

    expect(await screen.findByText('11-20 of 30')).toBeInTheDocument()
    expect(screen.getByText('Name contains: land')).toBeInTheDocument()
    expect(screen.getByRole('columnheader', { name: 'Number' })).toHaveAttribute('aria-sort', 'descending')
    expect([query.get('NameContains'), query.get('OrderBy'), query.get('Asc'), query.get('StartIndex')]).toEqual(['land', 'IsoId', 'false', '10'])

    await user.click(screen.getByRole('button', { name: 'Next' }))
    expect(await screen.findByText('21-30 of 30')).toBeInTheDocument()
    expect(window.location.search).toBe('?nameContains=land&sort=-IsoId&page=3')
    await go('back')

    expect(await screen.findByText('11-20 of 30')).toBeInTheDocument()
    expect(query.get('StartIndex')).toBe('10')
  })

  it.each([
    ['?page=5', '11-12 of 12', '?page=2'],
    ['?pageSize=50&page=9', '101-112 of 112', '?pageSize=50&page=3'],
  ])('goes to the last page when the page of %s is past the end', async (search, status, expected) => {
    const total = Number(status.split(' of ')[1])
    server.use(http.get('/api/v1/iso3166-countries', ({ request }) => HttpResponse.json(getCountries(request, total))))

    renderPage(<Countries />, `/countries${search}`)

    expect(await screen.findByText(status)).toBeInTheDocument()
    expect(window.location.search).toBe(expected)
  })
})
