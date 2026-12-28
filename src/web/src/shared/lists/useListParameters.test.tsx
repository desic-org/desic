import { screen } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import { describe, expect, it } from 'vitest'
import { go, renderPage } from '../../test/renderPage'
import type { Filter, FilterValues } from './filters'
import { useListParameters, type Order } from './useListParameters'

const columns = [{ property: 'Name' }, { property: 'Code' }, { property: 'Size' }]
const filters: Filter[] = [
  { kind: 'text', label: 'Name contains', property: 'NameContains' },
  { kind: 'text', label: 'City', property: 'City' },
  { kind: 'number', label: 'Iso id', property: 'IsoId' },
  { kind: 'yesNo', label: 'Has a user', property: 'HasUser' },
  { kind: 'dateTime', label: 'Created from', property: 'CreatedOnMin' },
  { kind: 'choice', label: 'Color', property: 'Color', offText: 'Any', choices: [['Red', 'Red'], ['Blue', 'Dark blue']] },
]

// shows what the hook reads from the address, and changes it with buttons
function List({ defaultOrder, savedPageSize }: { defaultOrder?: Order<string>; savedPageSize?: number }) {
  const { change, filterValues, order, pageSize, startIndex } = useListParameters(columns, 2, filters, savedPageSize, defaultOrder)
  return (
    <>
      <output>{JSON.stringify({ order: order.map((x) => `${x.ascending ? '' : '-'}${x.property}`), filterValues, pageSize, startIndex })}</output>
      <button onClick={() => change({ order: [{ ascending: true, property: 'Name' }] })}>Sort by Name</button>
      <button onClick={() => change({ order: [{ ascending: false, property: 'Code' }] })}>Sort by Code descending</button>
      <button onClick={() => change({ filterValues: { ...filterValues, NameContains: 'ada' } })}>Filter by ada</button>
      <button onClick={() => change({ filterValues: { ...filterValues, NameContains: undefined } })}>Remove ada</button>
      <button onClick={() => change({ startIndex: startIndex + 10 })}>Next</button>
      <button onClick={() => change({ startIndex: 0 })}>First</button>
      <button onClick={() => change({ pageSize: 25, startIndex: 25 })}>Second page of 25</button>
      <button onClick={() => change({ pageSize: 10 })}>Default size</button>
    </>
  )
}

function read() {
  return JSON.parse(screen.getByRole('status').textContent) as { filterValues: FilterValues; order: string[]; pageSize: number; startIndex: number } // without the filters that are undefined
}

describe('useListParameters', () => {
  it.each([
    ['', ['Name']],
    ['Code', ['Code']],
    ['-Code', ['-Code']],
    ['Name,-Code', ['Name', '-Code']],
    ['-Name,Code', ['-Name', 'Code']],
    ['Name,Name', ['Name']], // duplicate column
    ['Name,-Name', ['Name']],
    ['-Name,Name', ['-Name']],
    ['Code&sort=-Size', ['Code']], // duplicate parameter, the first one counts
    ['Name,-Code,Size', ['Name', '-Code']], // more than the list can be sorted by
    ['Unknown', ['Name']],
    ['unknown,-Code', ['-Code']],
    ['code', ['Name']], // case matters
    ['-', ['Name']],
    ['--Code', ['Name']],
    [',', ['Name']],
    [',Code', ['Code']],
  ])('reads the order of sort=%s as %j', (sort, expected) => {
    renderPage(<List />, `/list?sort=${sort}`)

    expect(read().order).toEqual(expected)
  })

  it.each([
    ['', ['-Code']],
    ['?sort=', ['-Code']],
    ['?sort=Unknown', ['-Code']],
    ['?sort=Name', ['Name']],
    ['?sort=Code', ['Code']],
    ['?sort=-Code', ['-Code']],
  ])('reads the order of "%s" as %j in a list that starts with -Code', (query, expected) => {
    renderPage(<List defaultOrder={{ ascending: false, property: 'Code' }} />, `/list${query}`)

    expect(read().order).toEqual(expected)
  })

  it('leaves only the order at the start of this list out of the address', async () => {
    const user = userEvent.setup()
    renderPage(<List defaultOrder={{ ascending: false, property: 'Code' }} />, '/list')

    await user.click(screen.getByRole('button', { name: 'Sort by Name' }))
    expect(window.location.search).toBe('?sort=Name')
    expect(read().order).toEqual(['Name'])

    await user.click(screen.getByRole('button', { name: 'Sort by Code descending' }))
    expect(window.location.search).toBe('')
    expect(read().order).toEqual(['-Code'])
  })

  it.each([
    ['', 0],
    ['1', 0],
    ['2', 10],
    ['10', 90],
    ['999999', 9999980],
    ['2&page=3', 10], // duplicate parameter, the first one counts
    ['0', 0],
    ['-1', 0],
    ['-2', 0],
    ['abc', 0],
    ['2abc', 0],
    ['1.5', 0],
    ['2.0', 0],
    ['1e1', 0],
    ['+2', 0],
    ['02', 0],
    ['%20', 0],
    ['1000000', 0], // too large to be a page
  ])('reads the start of page=%s as %i', (page, expected) => {
    renderPage(<List />, `/list?page=${page}`)

    expect(read().startIndex).toBe(expected)
  })

  it.each([
    ['', 10, 10],
    ['&pageSize=10', 10, 10],
    ['&pageSize=25', 25, 25],
    ['&pageSize=100', 100, 100],
    ['&pageSize=50&pageSize=25', 50, 50], // duplicate parameter, the first one counts
    ['&pageSize=5', 10, 10], // not one of the choices
    ['&pageSize=1000', 10, 10],
    ['&pageSize=025', 10, 10],
    ['&pageSize=', 10, 10],
    ['&pageSize=abc', 10, 10],
  ])('reads the page size and the start of page=2%s as %i and %i', (query, pageSize, startIndex) => {
    renderPage(<List />, `/list?page=2${query}`)

    expect(read()).toMatchObject({ pageSize, startIndex })
  })

  it.each([
    ['', 50, 0],
    ['page=1', 50, 0],
    ['page=0', 50, 0],
    ['pageSize=33', 50, 0],
    ['pageSize=10', 10, 0],
    ['pageSize=25&page=2', 25, 25],
    ['page=3', 10, 20], // never the saved one, so that a link to a page shows everyone the same items
    ['pageSize=33&page=3', 10, 20],
  ])('reads the page size and the start of ?%s as %i and %i when 50 is saved', (query, pageSize, startIndex) => {
    renderPage(<List savedPageSize={50} />, `/list?${query}`)

    expect(read()).toMatchObject({ pageSize, startIndex })
  })

  it('keeps the page size of the address when a filter changes and another one is saved', async () => {
    const user = userEvent.setup()
    renderPage(<List savedPageSize={50} />, '/list?page=3')

    await user.click(screen.getByRole('button', { name: 'Filter by ada' }))
    expect(window.location.search).toBe('?nameContains=ada&pageSize=10')

    await user.click(screen.getByRole('button', { name: 'Second page of 25' }))
    expect(window.location.search).toBe('?nameContains=ada&pageSize=25&page=2')
  })

  it('keeps the page size when a filter or the order changes, and leaves the default out of the address', async () => {
    const user = userEvent.setup()
    renderPage(<List />, '/list')

    await user.click(screen.getByRole('button', { name: 'Second page of 25' }))
    expect(window.location.search).toBe('?pageSize=25&page=2')

    await user.click(screen.getByRole('button', { name: 'Filter by ada' }))
    await user.click(screen.getByRole('button', { name: 'Sort by Code descending' }))
    expect(window.location.search).toBe('?nameContains=ada&sort=-Code&pageSize=25')

    await user.click(screen.getByRole('button', { name: 'Default size' }))
    expect(window.location.search).toBe('?nameContains=ada&sort=-Code')
  })

  it.each([
    ['nameContains=', {}],
    ['nameContains=ada', { NameContains: 'ada' }],
    ['nameContains=%20ada%20', { NameContains: 'ada' }],
    ['nameContains=%20', {}],
    ['nameContains=ada&nameContains=grace', { NameContains: 'ada' }], // duplicate parameter, the first one counts
    ['city=london&nameContains=ada', { City: 'london', NameContains: 'ada' }],
    ['NameContains=ada', {}], // case matters
    ['search=ada&code=a&nameContains=ada', { NameContains: 'ada' }], // the others aren't filters of this list
    ['isoId=36', { IsoId: 36 }],
    ['isoId=036', { IsoId: 36 }],
    ['isoId=0', { IsoId: 0 }],
    ['isoId=999999999', { IsoId: 999999999 }],
    ['isoId=1000000000', {}], // too long
    ['isoId=', {}],
    ['isoId=-1', {}],
    ['isoId=1.5', {}],
    ['isoId=1e1', { IsoId: 10 }],
    ['isoId=%20', {}],
    ['isoId=abc', {}],
    ['hasUser=true', { HasUser: true }],
    ['hasUser=false', { HasUser: false }],
    ['hasUser=', {}],
    ['hasUser=maybe', {}],
    ['hasUser=True', {}],
    ['hasUser=1', {}],
    ['createdOnMin=2026-12-09', { CreatedOnMin: '2026-12-09' }],
    ['createdOnMin=2026-12-09T14:30', { CreatedOnMin: '2026-12-09T14:30' }],
    ['createdOnMin=2026-12-09T14%3A30', { CreatedOnMin: '2026-12-09T14:30' }], // as the browser writes it
    ['createdOnMin=', {}],
    ['createdOnMin=2026-02-31', {}],
    ['createdOnMin=2026-12-09T14:30Z', {}], // the notation of the api
    ['color=Blue', { Color: 'Blue' }],
    ['color=', {}],
    ['color=blue', {}], // case matters
    ['color=Green', {}],
    ['hasUser=false&isoId=0&nameContains=0', { HasUser: false, IsoId: 0, NameContains: '0' }],
  ])('reads the filters of %s as %j', (query, expected) => {
    renderPage(<List />, `/list?${query}`)

    expect(read().filterValues).toEqual(expected)
  })

  it('keeps the other filters when one changes', async () => {
    const user = userEvent.setup()
    renderPage(<List />, '/list?city=london')

    await user.click(screen.getByRole('button', { name: 'Filter by ada' }))

    expect(read().filterValues).toEqual({ City: 'london', NameContains: 'ada' })
    expect(window.location.search).toBe('?nameContains=ada&city=london')

    await user.click(screen.getByRole('button', { name: 'Remove ada' }))

    expect(read().filterValues).toEqual({ City: 'london' })
    expect(window.location.search).toBe('?city=london')
  })

  it('keeps the values No and 0 in the address, and leaves out the invalid ones', async () => {
    const user = userEvent.setup()
    renderPage(<List />, '/list?hasUser=false&isoId=00&city=%20')

    await user.click(screen.getByRole('button', { name: 'Next' }))

    expect(window.location.search).toBe('?isoId=0&hasUser=false&page=2')
  })

  it('keeps the values of the address as they are when it is opened', () => {
    renderPage(<List />, '/list?nameContains=ada&sort=-Code,Name&page=3')

    expect(read()).toEqual({ filterValues: { NameContains: 'ada' }, order: ['-Code', 'Name'], pageSize: 10, startIndex: 20 })
    expect(window.location.search).toBe('?nameContains=ada&sort=-Code,Name&page=3')
  })

  it('leaves the values out of the address that are the default, and the invalid ones', async () => {
    const user = userEvent.setup()
    renderPage(<List />, '/list?nameContains=ada&sort=Unknown&page=0')

    await user.click(screen.getByRole('button', { name: 'Sort by Name' }))

    expect(window.location.search).toBe('?nameContains=ada')

    await user.click(screen.getByRole('button', { name: 'Remove ada' }))

    expect(window.location.search).toBe('')
  })

  it('starts at the first page when a filter or the order changes', async () => {
    const user = userEvent.setup()
    renderPage(<List />, '/list?page=3&sort=-Code')

    await user.click(screen.getByRole('button', { name: 'Filter by ada' }))

    expect(window.location.search).toBe('?nameContains=ada&sort=-Code')

    await user.click(screen.getByRole('button', { name: 'Next' }))
    expect(window.location.search).toBe('?nameContains=ada&sort=-Code&page=2')
    await user.click(screen.getByRole('button', { name: 'Sort by Name' }))

    expect(window.location.search).toBe('?nameContains=ada')
  })

  it('keeps filters and order when the page changes', async () => {
    const user = userEvent.setup()
    renderPage(<List />, '/list?nameContains=ada&sort=-Code')

    await user.click(screen.getByRole('button', { name: 'Next' }))
    expect(window.location.search).toBe('?nameContains=ada&sort=-Code&page=2')

    await user.click(screen.getByRole('button', { name: 'First' }))
    expect(window.location.search).toBe('?nameContains=ada&sort=-Code')
  })

  it('makes each change a step of the back button', async () => {
    const user = userEvent.setup()
    renderPage(<List />, '/list')

    await user.click(screen.getByRole('button', { name: 'Filter by ada' }))
    await user.click(screen.getByRole('button', { name: 'Sort by Code descending' }))
    await user.click(screen.getByRole('button', { name: 'Next' }))
    expect(read()).toEqual({ filterValues: { NameContains: 'ada' }, order: ['-Code'], pageSize: 10, startIndex: 10 })

    await go('back')
    expect(read()).toEqual({ filterValues: { NameContains: 'ada' }, order: ['-Code'], pageSize: 10, startIndex: 0 })
    await go('back')
    expect(read()).toEqual({ filterValues: { NameContains: 'ada' }, order: ['Name'], pageSize: 10, startIndex: 0 })
    await go('back')
    expect(read()).toEqual({ filterValues: {}, order: ['Name'], pageSize: 10, startIndex: 0 })
  })

  it('adds no step to the back button when nothing changes, e.g. when the same filter is applied again', async () => {
    const user = userEvent.setup()
    renderPage(<List />, '/list')

    await user.click(screen.getByRole('button', { name: 'Filter by ada' }))
    await user.click(screen.getByRole('button', { name: 'Filter by ada' }))
    await user.click(screen.getByRole('button', { name: 'Sort by Name' })) // the default, which the address doesn't have
    await user.click(screen.getByRole('button', { name: 'First' }))
    expect(read().filterValues).toEqual({ NameContains: 'ada' })

    await go('back')

    expect(read().filterValues).toEqual({})
  })

  it.each(['?sort=Code&nameContains=ada', '?nameContains=ada&page=0', '?nameContains=ada&sort=Unknown', '?nameContains=ada&x=1', '?nameContains=%20ada%20'])(
    'adds no step to the back button when the same filter is applied at %s, whatever else the address has',
    async (query) => {
      const user = userEvent.setup()
      window.history.pushState(null, '', '/') // removes the steps that going back in another test left ahead, which would hide a new one
      renderPage(<List />, `/list${query}`)
      const steps = window.history.length

      await user.click(screen.getByRole('button', { name: 'Filter by ada' }))

      expect(window.history.length).toBe(steps)
    },
  )

  it('goes from a page past the end to another page', async () => {
    const user = userEvent.setup()
    renderPage(<List />, '/list?page=5')

    await user.click(screen.getByRole('button', { name: 'First' }))

    expect(window.location.search).toBe('')
  })
})
