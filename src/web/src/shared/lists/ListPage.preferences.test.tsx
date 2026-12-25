import { screen, waitFor, within } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import { http, HttpResponse } from 'msw'
import { describe, expect, it } from 'vitest'
import type { ListPreference } from '../../api'
import { Countries } from '../../countries/Countries'
import { People } from '../../people/People'
import { Roles } from '../../roles/Roles'
import { createdAndModified, getPeople, pageProps } from '../../test/data'
import { go, renderPage } from '../../test/renderPage'
import { server } from '../../test/server'
import { Users } from '../../users/Users'
import { ItemPages } from '../items/itemPages'
import { ListPage } from './ListPage'

// shows the list of 112 people at an address, for a user who chose this before; returns which people it asks for (start+count), and what it saves
function start(address: string, saved?: Partial<ListPreference>, permissions = ['people.read']) {
  const loads: string[] = []
  const saves: unknown[] = []
  server.use(
    http.get('/api/v1/people', ({ request }) => {
      const query = new URL(request.url).searchParams
      loads.push(`${query.get('StartIndex')}+${query.get('Count')}`)
      return HttpResponse.json(getPeople(request, 112))
    }),
    http.put('/api/v1/me/preferences/lists/people', async ({ request }) => {
      saves.push(await request.json())
      return new HttpResponse(null, { status: 204 })
    }),
  )
  window.history.pushState(null, '', '/') // removes the steps that going back in another test left ahead, which would hide a new one
  renderPage(<People {...pageProps(permissions)} />, address, { lists: saved ? [{ addedColumns: [], hiddenColumns: [], list: 'people', ...saved }] : [] })
  return { loads, saves }
}

const perPage = () => screen.getByRole('combobox', { name: 'Per page' })

describe('the page size of a list', () => {
  it.each([
    ['/people', '1-50 of 112', '0+50'],
    ['/people?page=3', '21-30 of 112', '20+10'],
    ['/people?pageSize=25&page=2', '26-50 of 112', '25+25'],
    ['/people?pageSize=10', '1-10 of 112', '0+10'],
  ])('is the saved one only when the address does not say another one: %s shows %s', async (address, shown, load) => {
    const { loads, saves } = start(address, { pageSize: 50 })

    expect(await screen.findByText(shown)).toBeInTheDocument()

    expect(loads).toEqual([load]) // never another size first
    expect(saves).toEqual([]) // opening a link saves nothing
  })

  it.each<[string, number | undefined, string, string, string, 'step' | 'no step']>([
    ['', undefined, '25', '', '1-25', 'no step'],
    ['', 50, '10', '', '1-10', 'no step'],
    ['?nameContains=e', 50, '10', '?nameContains=e', '1-10', 'no step'],
    ['?page=1', undefined, '25', '', '1-25', 'no step'], // only tidied up
    ['?x=1', undefined, '25', '', '1-25', 'no step'],
    ['?pageSize=25', 50, '50', '', '1-50', 'step'],
    ['?pageSize=50', 50, '25', '', '1-25', 'step'], // the same size in the address as the saved one
    ['?pageSize=10', undefined, '25', '', '1-25', 'step'],
    ['?page=4', undefined, '25', '?pageSize=25&page=2', '26-50', 'step'], // the page with the item that was the first one
    ['?page=3', 50, '25', '', '1-25', 'step'],
    ['?page=3', 50, '50', '', '1-50', 'step'],
    ['?pageSize=25&page=2', 25, '10', '?page=3', '21-30', 'step'],
  ])('at "%s" with %s saved: choosing %s gives the address "%s" and shows %s, with %s of the back button', async (address, saved, chosen, newAddress, shown, step) => {
    const user = userEvent.setup()
    const { loads, saves } = start(`/people${address}`, saved ? { hiddenColumns: ['User'], pageSize: saved } : { hiddenColumns: ['User'] })
    const before = (await screen.findByText(/^\d+-\d+ of 112$/)).textContent
    const steps = window.history.length

    await user.selectOptions(perPage(), chosen)

    expect(await screen.findByText(`${shown} of 112`)).toBeInTheDocument()
    expect(perPage()).toHaveValue(chosen)
    expect(perPage()).toHaveFocus()
    expect(window.location.search).toBe(newAddress)
    expect(window.history.length - steps).toBe(step === 'step' ? 1 : 0)
    await waitFor(() => expect(saves).toEqual([{ addedColumns: [], hiddenColumns: ['User'], pageSize: Number(chosen) }])) // with what else was chosen for this list
    expect(loads).toHaveLength(2) // asked once for the new size

    if (step === 'no step') return
    await go('back')
    expect(await screen.findByText(before)).toBeInTheDocument()
    expect(window.location.search).toBe(address)
    expect(saves).toHaveLength(1)
  })

  it('stays the one of a link with a page number, also on the first page', async () => {
    const user = userEvent.setup()
    const { saves } = start('/people?page=2', { pageSize: 50 })
    expect(await screen.findByText('11-20 of 112')).toBeInTheDocument()

    await user.click(screen.getByRole('button', { name: 'Previous' }))
    expect(await screen.findByText('1-10 of 112')).toBeInTheDocument()
    expect(window.location.search).toBe('?pageSize=10')
    await user.click(screen.getByRole('button', { name: 'Next' }))
    expect(await screen.findByText('11-20 of 112')).toBeInTheDocument()
    expect(window.location.search).toBe('?page=2')
    expect(saves).toEqual([])
  })

  it('is in the address from the second page, when it is the saved one', async () => {
    const user = userEvent.setup()
    start('/people', { pageSize: 50 })
    expect(await screen.findByText('1-50 of 112')).toBeInTheDocument()

    await user.click(screen.getByRole('button', { name: 'Next' }))
    expect(await screen.findByText('51-100 of 112')).toBeInTheDocument()
    expect(window.location.search).toBe('?pageSize=50&page=2')
    await user.click(screen.getByRole('button', { name: 'Previous' }))
    expect(await screen.findByText('1-50 of 112')).toBeInTheDocument()
    expect(window.location.search).toBe('')
  })

  it.each([33, 0, 1000, null])('is the default when this version does not have the saved one (%s)', async (pageSize) => {
    start('/people', { pageSize })

    expect(await screen.findByText('1-10 of 112')).toBeInTheDocument()
    expect(perPage()).toHaveValue('10')
  })
})

const columnsButton = () => screen.getByRole('button', { name: 'Columns' })
const headers = () => screen.getAllByRole('columnheader').map((x) => x.textContent.replace(/[▲▼]/, ''))
const choices = () => within(screen.getByRole('group', { name: /^Columns of / })).getAllByRole<HTMLInputElement>('checkbox')
const choice = (name: string) => screen.getByRole('checkbox', { name })
const resetButton = () => screen.getByRole('button', { name: 'Reset columns and page size' })
const defaultColumns = ['Name', 'Given name', 'Family name', 'Created', 'Modified', 'User']

describe('the columns of a list', () => {
  it('can be hidden and shown, except the first one, which is visible and saved right away', async () => {
    const user = userEvent.setup()
    const { loads, saves } = start('/people', { pageSize: 25 })
    await screen.findByText('1-25 of 112')
    expect(headers()).toEqual(defaultColumns)

    await user.click(columnsButton())
    expect(choices().map((x) => [x.labels![0].textContent.trim(), x.checked])).toEqual([
      ['Given name', true],
      ['Family name', true],
      ['Created', true],
      ['Created by', false],
      ['Modified', true],
      ['Modified by', false],
      ['User', true],
      ['Id', false],
    ])
    await user.click(choice('Id'))
    expect(headers()).toEqual([...defaultColumns, 'Id'])
    await waitFor(() => expect(saves).toEqual([{ addedColumns: ['Id'], hiddenColumns: [], pageSize: 25 }]))
    await user.click(choice('User'))
    await user.click(choice('Created by'))
    expect(headers()).toEqual(['Name', 'Given name', 'Family name', 'Created', 'Created by', 'Modified', 'Id'])
    expect(screen.getAllByRole('row')[1]).toHaveTextContent('System')
    await waitFor(() => expect(saves.at(-1)).toEqual({ addedColumns: ['Created by', 'Id'], hiddenColumns: ['User'], pageSize: 25 }))
    await user.click(choice('User'))
    await user.click(choice('Id'))
    expect(headers()).toEqual(['Name', 'Given name', 'Family name', 'Created', 'Created by', 'Modified', 'User'])
    await waitFor(() => expect(saves.at(-1)).toEqual({ addedColumns: ['Created by'], hiddenColumns: [], pageSize: 25 }))
    expect(loads).toEqual(['0+25']) // the api always returns all values
  })

  it('ignores names that it does not know, and forgets them with the next choice', async () => {
    const user = userEvent.setup()
    // the first column can't be hidden, and an extra one isn't shown because it isn't hidden
    const { saves } = start('/people', { addedColumns: ['Gone', 'Name', 'User', 'Id'], hiddenColumns: ['Old', 'Name', 'Created by', 'Given name'] })
    await screen.findByText('1-10 of 112')
    expect(headers()).toEqual(['Name', 'Family name', 'Created', 'Modified', 'User', 'Id'])

    await user.click(columnsButton())
    await user.click(choice('Created'))

    await waitFor(() => expect(saves).toEqual([{ addedColumns: ['Id'], hiddenColumns: ['Given name', 'Created'] }]))
  })

  it.each([
    ['', 50, '', 'no step'],
    ['?pageSize=25', 50, '', 'step'],
    ['?page=3', 50, '?page=3', 'no step'],
    ['?pageSize=25&page=2', 25, '?page=3', 'step'],
  ])('go back to the defaults with the page size, at "%s" with %i saved', async (address, pageSize, newAddress, step) => {
    const user = userEvent.setup()
    const { saves } = start(`/people${address}`, { addedColumns: ['Id'], hiddenColumns: ['User', 'Created'], pageSize })
    await screen.findByText(/ of 112$/)
    const steps = window.history.length

    await user.click(columnsButton())
    await user.click(resetButton())

    expect(await screen.findByText(newAddress ? '21-30 of 112' : '1-10 of 112')).toBeInTheDocument()
    expect(headers()).toEqual(defaultColumns)
    expect(choices().filter((x) => x.checked)).toHaveLength(5)
    expect(resetButton()).toHaveFocus() // and the panel stays open
    expect(window.location.search).toBe(newAddress)
    expect(window.history.length - steps).toBe(step === 'step' ? 1 : 0)
    await waitFor(() => expect(saves).toEqual([{ addedColumns: [], hiddenColumns: [] }]))
  })

  it('are chosen in a panel that closes with Escape, also after a click between the names, and by clicking elsewhere', async () => {
    const user = userEvent.setup()
    start('/people')
    await screen.findByText('1-10 of 112')

    await user.click(columnsButton())
    expect(columnsButton()).toHaveAttribute('aria-expanded', 'true')
    await user.click(screen.getByRole('group', { name: 'Columns of people' }))
    await user.keyboard('{Escape}')
    expect(columnsButton()).toHaveAttribute('aria-expanded', 'false')
    expect(screen.queryByRole('group', { name: 'Columns of people' })).not.toBeInTheDocument()
    expect(columnsButton()).toHaveFocus()

    await user.click(columnsButton())
    await user.click(screen.getByRole('heading', { name: 'People' }))
    expect(screen.queryByRole('group', { name: 'Columns of people' })).not.toBeInTheDocument()
  })

  it('keep the order of the list when the column that it is sorted by is hidden', async () => {
    const user = userEvent.setup()
    start('/people?sort=-GivenName')
    await screen.findByRole('table', { name: 'Sorted by Given name (descending)' })
    const sortBy = screen.getByRole('combobox', { name: 'Sort by' })
    const offered = () => within(sortBy).getAllByRole('option').map((x) => x.textContent)
    expect(offered()).toEqual(['Name', 'Given name', 'Family name', 'Created', 'Modified'])

    await user.click(columnsButton())
    await user.click(choice('Given name'))
    await user.click(choice('Family name'))
    await user.click(choice('Id'))

    expect(screen.getByRole('table', { name: 'Sorted by Given name (descending)' })).toBeInTheDocument()
    expect(window.location.search).toBe('?sort=-GivenName')
    expect(sortBy).toHaveValue('GivenName')
    expect(offered()).toEqual(['Name', 'Given name', 'Created', 'Modified', 'Id']) // what is shown, and what it is sorted by now
    await user.selectOptions(sortBy, 'Name')
    expect(await screen.findByRole('table', { name: 'Sorted by Name (ascending)' })).toBeInTheDocument()
    expect(offered()).toEqual(['Name', 'Created', 'Modified', 'Id'])
  })

  it('always have "Deleted" while the list has deleted items, which can not be hidden', async () => {
    const user = userEvent.setup()
    start('/people?deleted=Include', { hiddenColumns: ['Deleted', ...defaultColumns] }, ['people.read', 'people.read-deleted'])
    await screen.findByText('1-10 of 112')
    expect(headers()).toEqual(['Name', 'Deleted'])

    await user.click(columnsButton())

    expect(choices()).toHaveLength(8)
    expect(screen.queryByRole('checkbox', { name: 'Deleted' })).not.toBeInTheDocument()
  })

  it('do not include the ones with buttons', async () => {
    const user = userEvent.setup()
    server.use(http.get('/api/v1/people', ({ request }) => HttpResponse.json(getPeople(request, 1))))
    const columns = [
      { label: 'Number', property: 'Id' as const, value: ({ id }: { id: string }) => id },
      { label: 'Text', value: () => 'x' },
      { isAction: true, label: 'Remove', value: () => <button>Remove it</button> },
    ]
    renderPage(<ListPage canReadDeleted={false} columns={columns} heading="People" name="people" path="/v1/people" />, '/', { lists: [{ addedColumns: [], hiddenColumns: ['Remove'], list: 'people' }] })
    await screen.findByText('1-1 of 1')
    expect(headers()).toEqual(['Number', 'Text', 'Remove'])

    await user.click(columnsButton())

    expect(choices().map((x) => x.labels![0].textContent.trim())).toEqual(['Text'])
  })

  // the same extra ones in every list, and nothing else changes for a user who never chose anything
  const shared = ['Created', 'Created by', 'Modified', 'Modified by']
  it.each([
    ['countries', <Countries />, ['Name', 'Alpha-2', 'Alpha-3', 'Number'], ['Alpha-2', 'Alpha-3', 'Number', ...shared, 'Id']],
    ['people', <People {...pageProps()} />, defaultColumns, ['Given name', 'Family name', ...shared, 'User', 'Id']],
    ['roles', <Roles {...pageProps()} />, ['Name', 'Created', 'Modified'], [...shared, 'Id']],
    ['users', <Users {...pageProps()} />, ['Username', 'Name', 'Active', 'Created', 'Modified'], ['Name', 'Active', ...shared, 'Id']],
  ])('of the %s are the expected ones, with names that the api can save', async (name, list, shown, offered) => {
    const user = userEvent.setup()
    server.use(http.get(/\/api\/v1\/(iso3166-countries|people|roles|users)$/, () => HttpResponse.json({ items: [{ alpha2: 'af', alpha3: 'afg', id: '1', isoId: 4, name: 'A', username: 'a', ...createdAndModified('2026-01-01T10:00:00Z') }], startIndex: 0, totalCount: 1 })))
    renderPage(list)
    await screen.findByText('1-1 of 1')
    expect(headers()).toEqual(shown)

    await user.click(columnsButton())

    expect(screen.getByRole('group', { name: `Columns of ${name}` })).toBeInTheDocument()
    const names = choices().map((x) => x.labels![0].textContent.trim())
    expect(names).toEqual(offered)
    expect(new Set([shown[0], ...names]).size).toBe(names.length + 1) // they are saved by name
    expect(names.filter((x) => x.length > 50)).toEqual([]) // UserListPreference.MaxLengthColumn
  })

  it('make cards of the countries on a phone only while there is an extra one', async () => {
    const user = userEvent.setup()
    server.use(
      http.get('/api/v1/iso3166-countries', () => HttpResponse.json({ items: [{ alpha2: 'af', alpha3: 'afg', id: 'c1', isoId: 4, name: 'Afghanistan', ...createdAndModified('2026-01-01T10:00:00Z') }], startIndex: 0, totalCount: 1 })),
      http.put('/api/v1/me/preferences/lists/iso3166-countries', () => new HttpResponse(null, { status: 204 })),
    )
    renderPage(<Countries />)
    await screen.findByText('1-1 of 1')
    const expectCards = (hasCards: boolean) => {
      expect(screen.getByRole('table').classList.contains('cards')).toBe(hasCards)
      expect(screen.getByRole('table').parentElement!.classList.contains('scrolls')).toBe(hasCards) // in a narrow window only the list scrolls sideways
      expect(screen.queryAllByRole('combobox', { name: 'Sort by' })).toHaveLength(hasCards ? 1 : 0)
    }
    expectCards(false)

    await user.click(columnsButton())
    await user.click(choice('Number'))
    expectCards(false)
    await user.click(choice('Id'))
    expectCards(true)
    expect(screen.getByRole('cell', { name: 'c1' })).toBeInTheDocument()
    await user.click(choice('Id'))
    expectCards(false)
  })

  it.each([true, false])('show by whom, with a link to that user for who may see users (%s)', async (canSeeUsers) => {
    const by = { id: '7', name: 'alice', type: { key: 'user', name: 'User' } }
    const item = { alpha2: 'af', alpha3: 'afg', id: 'c1', isoId: 4, name: 'Afghanistan', ...createdAndModified('2026-01-01T10:00:00Z') }
    server.use(http.get('/api/v1/iso3166-countries', () => HttpResponse.json({ items: [{ ...item, modified: { ...item.modified, by } }], startIndex: 0, totalCount: 1 })))
    renderPage(
      <ItemPages value={(type, id) => (canSeeUsers && type === 'user' ? `/users/${id}` : undefined)}>
        <Countries />
      </ItemPages>,
      '/countries',
      { lists: [{ addedColumns: ['Created by', 'Modified by'], hiddenColumns: [], list: 'iso3166-countries' }] },
    )

    expect(await screen.findByRole('row', { name: canSeeUsers ? 'Afghanistan AF AFG 004 System User alice' : 'Afghanistan AF AFG 004 System alice' })).toBeInTheDocument()
    expect(screen.queryAllByRole('link').map((x) => x.getAttribute('href'))).toEqual(canSeeUsers ? ['/users/7'] : [])
  })
})
