import { screen } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import { describe, expect, it } from 'vitest'
import { go, renderPage } from './test/renderPage'
import { useListParameters } from './useListParameters'

const columns = [{ property: 'Name' }, { property: 'Code' }, { property: 'Size' }]

// shows what the hook reads from the address, and changes it with buttons
function List() {
  const { change, order, search, startIndex } = useListParameters(columns, 10, 2)
  return (
    <>
      <output>{JSON.stringify({ order: order.map((x) => `${x.ascending ? '' : '-'}${x.property}`), search, startIndex })}</output>
      <button onClick={() => change({ order: [{ ascending: true, property: 'Name' }] })}>Sort by Name</button>
      <button onClick={() => change({ order: [{ ascending: false, property: 'Code' }] })}>Sort by Code descending</button>
      <button onClick={() => change({ search: 'ada' })}>Search ada</button>
      <button onClick={() => change({ search: '' })}>Clear search</button>
      <button onClick={() => change({ startIndex: startIndex + 10 })}>Next</button>
      <button onClick={() => change({ startIndex: 0 })}>First</button>
    </>
  )
}

function read() {
  return JSON.parse(screen.getByRole('status').textContent) as { order: string[]; search: string; startIndex: number }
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
    ['', ''],
    ['ada', 'ada'],
    ['%20ada%20', 'ada'],
    ['%20', ''],
    ['ada&search=grace', 'ada'], // duplicate parameter, the first one counts
  ])('reads the search text of search=%s as "%s"', (search, expected) => {
    renderPage(<List />, `/list?search=${search}`)

    expect(read().search).toBe(expected)
  })

  it('keeps the values of the address as they are when it is opened', () => {
    renderPage(<List />, '/list?search=ada&sort=-Code,Name&page=3')

    expect(read()).toEqual({ order: ['-Code', 'Name'], search: 'ada', startIndex: 20 })
    expect(window.location.search).toBe('?search=ada&sort=-Code,Name&page=3')
  })

  it('leaves the values out of the address that are the default, and the invalid ones', async () => {
    const user = userEvent.setup()
    renderPage(<List />, '/list?search=ada&sort=Unknown&page=0')

    await user.click(screen.getByRole('button', { name: 'Sort by Name' }))

    expect(window.location.search).toBe('?search=ada')

    await user.click(screen.getByRole('button', { name: 'Clear search' }))

    expect(window.location.search).toBe('')
  })

  it('starts at the first page when the search or the order changes', async () => {
    const user = userEvent.setup()
    renderPage(<List />, '/list?page=3&sort=-Code')

    await user.click(screen.getByRole('button', { name: 'Search ada' }))

    expect(window.location.search).toBe('?search=ada&sort=-Code')

    await user.click(screen.getByRole('button', { name: 'Next' }))
    expect(window.location.search).toBe('?search=ada&sort=-Code&page=2')
    await user.click(screen.getByRole('button', { name: 'Sort by Name' }))

    expect(window.location.search).toBe('?search=ada')
  })

  it('keeps search and order when the page changes', async () => {
    const user = userEvent.setup()
    renderPage(<List />, '/list?search=ada&sort=-Code')

    await user.click(screen.getByRole('button', { name: 'Next' }))
    expect(window.location.search).toBe('?search=ada&sort=-Code&page=2')

    await user.click(screen.getByRole('button', { name: 'First' }))
    expect(window.location.search).toBe('?search=ada&sort=-Code')
  })

  it('makes each change a step of the back button', async () => {
    const user = userEvent.setup()
    renderPage(<List />, '/list')

    await user.click(screen.getByRole('button', { name: 'Search ada' }))
    await user.click(screen.getByRole('button', { name: 'Sort by Code descending' }))
    await user.click(screen.getByRole('button', { name: 'Next' }))
    expect(read()).toEqual({ order: ['-Code'], search: 'ada', startIndex: 10 })

    await go('back')
    expect(read()).toEqual({ order: ['-Code'], search: 'ada', startIndex: 0 })
    await go('back')
    expect(read()).toEqual({ order: ['Name'], search: 'ada', startIndex: 0 })
    await go('back')
    expect(read()).toEqual({ order: ['Name'], search: '', startIndex: 0 })
  })

  it('adds no step to the back button when nothing changes, e.g. when the same text is searched again', async () => {
    const user = userEvent.setup()
    renderPage(<List />, '/list')

    await user.click(screen.getByRole('button', { name: 'Search ada' }))
    await user.click(screen.getByRole('button', { name: 'Search ada' }))
    await user.click(screen.getByRole('button', { name: 'Sort by Name' })) // the default, which the address doesn't have
    await user.click(screen.getByRole('button', { name: 'First' }))
    expect(read().search).toBe('ada')

    await go('back')

    expect(read().search).toBe('')
  })

  it.each(['?sort=Code&search=ada', '?search=ada&page=0', '?search=ada&sort=Unknown', '?search=ada&x=1', '?search=%20ada%20'])(
    'adds no step to the back button when the same text is searched at %s, whatever else the address has',
    async (query) => {
      const user = userEvent.setup()
      window.history.pushState(null, '', '/') // removes the steps that going back in another test left ahead, which would hide a new one
      renderPage(<List />, `/list${query}`)
      const steps = window.history.length

      await user.click(screen.getByRole('button', { name: 'Search ada' }))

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
