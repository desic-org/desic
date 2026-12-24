import { act, screen, within } from '@testing-library/react'
import userEvent, { type UserEvent } from '@testing-library/user-event'
import { http, HttpResponse } from 'msw'
import { useState } from 'react'
import { describe, expect, it, vi } from 'vitest'
import { createDateFormats, DateFormats } from '../shared/dates/dateFormats'
import { createdAndModified, deleted, getPeople, pageProps } from '../test/data'
import { go, renderPage } from '../test/renderPage'
import { server } from '../test/server'
import { People } from './People'

describe('People', () => {
  it('shows the names, and whether the person belongs to a user', async () => {
    server.use(
      http.get('/api/v1/people', () =>
        HttpResponse.json({
          items: [
            { ...createdAndModified('2026-01-01T10:00:00Z', '2027-03-01T10:00:00Z'), displayName: 'Ada Lovelace', familyName: 'Lovelace', givenName: 'Ada', id: '1', userId: '9' },
            { ...createdAndModified('2026-01-01T10:00:00Z'), id: '2' },
            { ...createdAndModified('2026-01-01T10:00:00Z'), familyName: 'Hopper', givenName: 'Grace', id: '3' },
          ],
          startIndex: 0,
          totalCount: 3,
        }),
      ),
    )

    renderPage(<People {...pageProps(['people.read'])} />)

    expect(await screen.findByRole('row', { name: /^Ada Lovelace Ada Lovelace .*2026.*2027.* Yes$/ })).toBeInTheDocument()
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

  // answers like the api, with two people of whom Grace is deleted; returns the options and orders that were asked for
  function useDeletedPeople(wait: (option: string) => Promise<void> | undefined = () => undefined) {
    const asked: string[] = []
    const [ada, grace] = [{ ...createdAndModified('2026-01-01T10:00:00Z'), displayName: 'Ada', id: '1' }, { ...createdAndModified('2026-01-01T10:00:00Z'), deleted, displayName: 'Grace', id: '2' }]
    server.use(
      http.get('/api/v1/people', async ({ request }) => {
        const query = new URL(request.url).searchParams
        const option = query.get('Deleted') ?? ''
        asked.push([option, query.get('OrderBy'), query.get('Asc')].join(' ').trim())
        await wait(option)
        const items = option === '' ? [ada] : option === 'Only' ? [grace] : [ada, grace]
        return HttpResponse.json({ items, startIndex: 0, totalCount: items.length })
      }),
    )
    return asked
  }
  const mayReadDeleted = pageProps(['people.read', 'people.read-deleted'])

  it('shows deleted people only after choosing it, with when they were deleted', async () => {
    const user = userEvent.setup()
    const asked = useDeletedPeople()
    renderPage(<People {...mayReadDeleted} />)
    await screen.findByRole('link', { name: 'Ada' })
    expect(screen.queryByRole('columnheader', { name: 'Deleted' })).not.toBeInTheDocument()

    await user.click(screen.getByRole('button', { name: 'Filter' }))
    await user.selectOptions(screen.getByRole('combobox', { name: 'Filter by' }), 'Deleted')
    const choices = within(screen.getByRole('combobox', { name: 'Deleted' })).getAllByRole<HTMLOptionElement>('option')
    expect(choices.map((x) => [x.textContent, x.selected])).toEqual([['Excluded', true], ['Included', false], ['Only', false]])
    await user.selectOptions(screen.getByRole('combobox', { name: 'Deleted' }), 'Included')
    await user.click(screen.getByRole('button', { name: 'Apply' }))

    expect(await screen.findByRole('row', { name: /^Grace .* No .*2026/ })).toBeInTheDocument()
    expect(screen.getByRole('row', { name: /^Ada .* No No$/ })).toBeInTheDocument()
    expect(window.location.search).toBe('?deleted=Include')
    expect(asked).toEqual(['DisplayName true', 'Include DisplayName true'])

    await user.click(screen.getByRole('button', { name: 'Remove filter Deleted: Included' }))

    await vi.waitFor(() => expect(screen.queryByRole('link', { name: 'Grace' })).not.toBeInTheDocument())
    expect(screen.queryByRole('columnheader', { name: 'Deleted' })).not.toBeInTheDocument()
    expect(screen.getByRole('button', { name: 'Filter' })).toHaveFocus()
  })

  it('has the column "Deleted" on every page of a list with deleted people, also when nobody on it is deleted', async () => {
    server.use(http.get('/api/v1/people', ({ request }) => HttpResponse.json(getPeople(request, 12))))
    renderPage(<People {...mayReadDeleted} />, '/people?deleted=Include')

    expect(await screen.findByRole('columnheader', { name: 'Deleted' })).toBeInTheDocument()
  })

  it('turns "Deleted" on with only a date in the address, says so in the badges and the panel, and removes the date when it is turned off', async () => {
    const user = userEvent.setup()
    const asked = useDeletedPeople()
    renderPage(<DateFormats value={createDateFormats({ locale: 'en-US', timeZone: 'UTC' })}><People {...mayReadDeleted} /></DateFormats>, '/people?deletedOnMin=2026-12-01')
    expect(await screen.findByRole('row', { name: /^Grace .*12\/09\/2026/ })).toBeInTheDocument()
    expect(screen.getAllByRole('listitem').map((x) => x.textContent)).toEqual(['Deleted: Only', 'Deleted from: 12/01/2026'])

    await user.click(screen.getByRole('button', { name: 'Filter, 2 active' }))
    await user.selectOptions(screen.getByRole('combobox', { name: 'Filter by' }), 'Deleted')
    expect(screen.getByRole('combobox', { name: 'Deleted' })).toHaveDisplayValue('Only')
    await user.selectOptions(screen.getByRole('combobox', { name: 'Deleted' }), 'Excluded')
    await user.click(screen.getByRole('button', { name: 'Apply' }))

    expect(await screen.findByRole('link', { name: 'Ada' })).toBeInTheDocument()
    expect(window.location.search).toBe('')
    expect(asked).toEqual(['Only DisplayName true', 'DisplayName true'])
  })

  it('removes the dates with the badge "Deleted", but keeps "Deleted" when the date is removed', async () => {
    const user = userEvent.setup()
    useDeletedPeople()
    renderPage(<People {...mayReadDeleted} />, '/people?deleted=Only&deletedOnMin=2026-12-01&deletedOnMax=2026-12-19')
    await user.click(await screen.findByRole('button', { name: 'Remove filter Deleted: Only' }))
    expect(await screen.findByRole('link', { name: 'Ada' })).toBeInTheDocument()
    expect(window.location.search).toBe('')
    expect(screen.getByRole('button', { name: 'Filter' })).toHaveFocus()

    await go('back')
    await user.click(await screen.findByRole('button', { name: /^Remove filter Deleted from/ }))
    expect(window.location.search).toBe('?deleted=Only&deletedOnMax=2026-12-19')
    await user.click(screen.getByRole('button', { name: /^Remove filter Deleted until/ }))
    expect(window.location.search).toBe('?deleted=Only')
  })

  it('has nothing for deleted people without the permission, and ignores them in the address', async () => {
    const user = userEvent.setup()
    const asked = useDeletedPeople()
    renderPage(<People {...pageProps(['people.read', 'users.read-deleted'])} />, '/people?deleted=Include&deletedOnMin=2026-12-01&sort=-DeletedOn')

    expect(await screen.findByRole('link', { name: 'Ada' })).toBeInTheDocument()
    expect(asked).toEqual(['DisplayName true'])
    expect(screen.queryByRole('columnheader', { name: 'Deleted' })).not.toBeInTheDocument()
    await user.click(screen.getByRole('button', { name: 'Filter' }))
    expect(within(screen.getByRole('combobox', { name: 'Filter by' })).getAllByRole('option').filter((x) => x.textContent.startsWith('Deleted'))).toEqual([])
  })

  it('ignores the order by when people were deleted in the address of a list without them', async () => {
    const asked = useDeletedPeople()
    renderPage(<People {...mayReadDeleted} />, '/people?sort=-DeletedOn')

    expect(await screen.findByRole('table', { name: 'Sorted by Name (ascending)' })).toBeInTheDocument()
    expect(asked).toEqual(['DisplayName true'])
  })

  it('sorts by when people were deleted, only while the list has them, and again after going back', async () => {
    const user = userEvent.setup()
    const asked = useDeletedPeople()
    renderPage(<People {...mayReadDeleted} />, '/people?deleted=Only')

    await user.click(await screen.findByRole('button', { name: 'Deleted' }))
    await user.click(await screen.findByRole('button', { name: 'Deleted' }))
    expect(await screen.findByRole('table', { name: 'Sorted by Deleted (descending)' })).toBeInTheDocument()
    expect(window.location.search).toBe('?deleted=Only&sort=-DeletedOn')

    await user.click(screen.getByRole('button', { name: 'Remove filter Deleted: Only' }))
    expect(await screen.findByRole('link', { name: 'Ada' })).toBeInTheDocument()
    expect(window.location.search).toBe('')
    expect(screen.getByRole('table', { name: 'Sorted by Name (ascending)' })).toBeInTheDocument()

    await go('back')
    expect(await screen.findByRole('table', { name: 'Sorted by Deleted (descending)' })).toBeInTheDocument()
    expect(asked).toEqual(['Only DisplayName true', 'Only DeletedOn true', 'Only DeletedOn false', 'DisplayName true', 'Only DeletedOn false'])
  })

  it('keeps saying that someone is deleted until the list without them is there, which can no longer be sorted by it', async () => {
    const user = userEvent.setup()
    let answer = () => {}
    const gate = new Promise<void>((resolve) => (answer = resolve))
    useDeletedPeople((option) => (option === '' ? gate : undefined))
    renderPage(<People {...mayReadDeleted} />, '/people?deleted=Include&sort=-CreatedOn')
    await user.click(await screen.findByRole('button', { name: 'Remove filter Deleted: Included' }))

    expect(screen.getByRole('row', { name: /^Grace .* No .*2026/ })).toBeInTheDocument()
    await user.click(screen.getByRole('button', { name: 'Deleted' }))
    expect(window.location.search).toBe('?sort=-CreatedOn')
    answer()

    await vi.waitFor(() => expect(screen.queryByRole('link', { name: 'Grace' })).not.toBeInTheDocument())
    expect(screen.queryByRole('columnheader', { name: 'Deleted' })).not.toBeInTheDocument()
  })

  it('moves the focus to the filter button when going back removes the header "Deleted", which has it', async () => {
    const user = userEvent.setup()
    useDeletedPeople()
    renderPage(<People {...mayReadDeleted} />)
    await screen.findByRole('link', { name: 'Ada' })
    await user.click(screen.getByRole('button', { name: 'Filter' }))
    await user.selectOptions(screen.getByRole('combobox', { name: 'Filter by' }), 'Deleted')
    await user.selectOptions(screen.getByRole('combobox', { name: 'Deleted' }), 'Included')
    await user.click(screen.getByRole('button', { name: 'Apply' }))
    act(() => screen.getByRole('button', { name: 'Deleted' }).focus())

    await go('back')

    await vi.waitFor(() => expect(screen.queryByRole('columnheader', { name: 'Deleted' })).not.toBeInTheDocument())
    expect(screen.getByRole('button', { name: 'Filter' })).toHaveFocus()
  })

  it('shows the message of the api when the permission was lost in the meantime, and the list again without the filter', async () => {
    const user = userEvent.setup()
    useDeletedPeople()
    server.use(http.get('/api/v1/people', ({ request }) => (request.url.includes('Deleted=') ? HttpResponse.json({ detail: 'You need people.read-deleted' }, { status: 403 }) : undefined)))
    renderPage(<People {...mayReadDeleted} />, '/people?deleted=Include')
    expect(await screen.findByRole('alert')).toHaveTextContent('You need people.read-deleted')

    await user.click(screen.getByRole('button', { name: 'Remove filter Deleted: Included' }))

    expect(await screen.findByRole('link', { name: 'Ada' })).toBeInTheDocument()
    expect(screen.queryByRole('alert')).not.toBeInTheDocument()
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
        return HttpResponse.json({ items: [{ ...createdAndModified('2026-01-01T10:00:00Z'), displayName, id: '1' }], startIndex: 0, totalCount: 1 })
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

    await user.click(screen.getByRole('button', { name: 'Modified' }))

    expect(await screen.findByRole('link', { name: 'Sorted by ModifiedOn true' })).toBeInTheDocument()
  })

  it('sorts with "Sort by" like the headers, and the button changes the direction and its name', async () => {
    const user = userEvent.setup()
    server.use(
      http.get('/api/v1/people', ({ request }) => {
        const query = new URL(request.url).searchParams
        const displayName = `Sorted by ${query.getAll('OrderBy').join()} ${query.getAll('Asc').join()}`
        return HttpResponse.json({ items: [{ ...createdAndModified('2026-01-01T10:00:00Z'), displayName, id: '1' }], startIndex: 0, totalCount: 1 })
      }),
    )
    renderPage(<People {...pageProps(['people.read'])} />)
    expect(await screen.findByRole('link', { name: 'Sorted by DisplayName true' })).toBeInTheDocument()
    expect(screen.getByRole('combobox', { name: 'Sort by' })).toHaveValue('DisplayName')
    expect(within(screen.getByRole('combobox', { name: 'Sort by' })).getAllByRole('option').map((option) => option.textContent)).toEqual(['Name', 'Given name', 'Family name', 'Created', 'Modified']) // only what can be sorted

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

  it('filters by name with one click, typing and Enter, starting at the first page', async () => {
    const user = userEvent.setup()
    const names: (string | null)[] = []
    server.use(
      http.get('/api/v1/people', ({ request }) => {
        const name = new URL(request.url).searchParams.get('NameContains')
        names.push(name)
        return HttpResponse.json(getPeople(request, name ? 11 : 12))
      }),
    )
    renderPage(<People {...pageProps(['people.read'])} />)
    await user.click(await screen.findByRole('button', { name: 'Next' }))
    expect(await screen.findByText('11-12 of 12')).toBeInTheDocument()

    await user.click(screen.getByRole('button', { name: 'Filter', expanded: false }))

    expect(screen.getByRole('button', { name: 'Filter', expanded: true })).toBeInTheDocument()
    expect(screen.getByRole('search', { name: 'Filter people' })).toBeInTheDocument()
    expect(screen.getByRole('searchbox', { name: 'Name contains' })).toHaveFocus()

    await user.keyboard(' Zoë ')
    expect(names).toEqual([null, null]) // nothing is requested while typing
    await user.keyboard('{Enter}')

    expect(await screen.findByText('1-10 of 11')).toBeInTheDocument()
    expect(names).toEqual([null, null, 'Zoë'])
    expect(window.location.search).toBe('?nameContains=Zo%C3%AB')
    expect(screen.queryByRole('search')).not.toBeInTheDocument()
    expect(screen.getByRole('button', { name: 'Filter, 1 active', expanded: false })).toHaveFocus()
    expect(within(screen.getByRole('list', { name: 'Active filters' })).getByText('Name contains: Zoë')).toBeInTheDocument()
  })

  it('shows the current value when the panel is opened again, and an empty one removes the filter', async () => {
    const user = userEvent.setup()
    server.use(http.get('/api/v1/people', ({ request }) => HttpResponse.json(getPeople(request, new URL(request.url).searchParams.has('NameContains') ? 11 : 12))))
    renderPage(<People {...pageProps(['people.read'])} />, '/people?nameContains=Zo%C3%AB')
    expect(await screen.findByText('1-10 of 11')).toBeInTheDocument()

    await user.click(screen.getByRole('button', { name: 'Filter, 1 active' }))
    expect(screen.getByRole('searchbox')).toHaveValue('Zoë')
    await user.clear(screen.getByRole('searchbox'))
    await user.keyboard(' {Enter}')

    expect(await screen.findByText('1-10 of 12')).toBeInTheDocument()
    expect(window.location.search).toBe('')
    expect(screen.queryByRole('list', { name: 'Active filters' })).not.toBeInTheDocument()
    expect(screen.getByRole('button', { name: 'Filter' })).toHaveFocus()
  })

  it.each<[string, (user: UserEvent) => Promise<void>, boolean]>([
    ['Escape', (user) => user.keyboard('{Escape}'), true],
    ['Escape after a click on its padding', (user) => user.click(screen.getByRole('search')).then(() => user.keyboard('{Escape}')), true],
    ['the filter button', (user) => user.click(screen.getByRole('button', { name: 'Filter, 1 active' })), true],
    ['a click elsewhere', (user) => user.click(screen.getByText('1-10 of 12')), false],
    ['Tab past "Apply"', (user) => user.tab().then(() => user.tab()), false],
  ])('closes the panel with %s, and forgets what was typed', async (_, close, focusesFilterButton) => {
    const user = userEvent.setup()
    server.use(http.get('/api/v1/people', ({ request }) => HttpResponse.json(getPeople(request, 12))))
    renderPage(<People {...pageProps(['people.read'])} />, '/people?nameContains=Ada')
    await screen.findByText('1-10 of 12')
    await user.click(screen.getByRole('button', { name: 'Filter, 1 active' }))
    await user.clear(screen.getByRole('searchbox'))
    await user.keyboard('Grace')
    expect(window.location.search).toBe('?nameContains=Ada') // not while typing

    await close(user)

    expect(screen.queryByRole('search')).not.toBeInTheDocument()
    expect(document.activeElement === screen.getByRole('button', { name: 'Filter, 1 active' })).toBe(focusesFilterButton)
    expect(window.location.search).toBe('?nameContains=Ada')

    await user.click(screen.getByRole('button', { name: 'Filter, 1 active' }))

    expect(screen.getByRole('searchbox')).toHaveValue('Ada')
  })

  it('keeps the panel open when text is selected by dragging, and the mouse is released outside', async () => {
    const user = userEvent.setup()
    server.use(http.get('/api/v1/people', ({ request }) => HttpResponse.json(getPeople(request, 12))))
    renderPage(<People {...pageProps(['people.read'])} />)
    await user.click(await screen.findByRole('button', { name: 'Filter' }))
    await user.keyboard('Ada')

    await user.pointer([{ keys: '[MouseLeft>]', target: screen.getByRole('searchbox') }, { target: screen.getByRole('table') }, { keys: '[/MouseLeft]' }])

    expect(screen.getByRole('searchbox')).toHaveValue('Ada')

    await user.click(screen.getByRole('table'))

    expect(screen.queryByRole('searchbox')).not.toBeInTheDocument()
  })

  it('removes a filter with its badge, and moves the focus to the filter button', async () => {
    const user = userEvent.setup()
    server.use(http.get('/api/v1/people', ({ request }) => HttpResponse.json(getPeople(request, new URL(request.url).searchParams.has('NameContains') ? 11 : 12))))
    renderPage(<People {...pageProps(['people.read'])} />, '/people?nameContains=Ada&sort=GivenName&page=2')
    expect(await screen.findByText('11-11 of 11')).toBeInTheDocument()
    const remove = screen.getByRole('button', { name: 'Remove filter Name contains: Ada' })
    expect(remove).toHaveAttribute('title', 'Remove filter Name contains: Ada')

    await user.click(remove)

    expect(await screen.findByText('1-10 of 12')).toBeInTheDocument()
    expect(window.location.search).toBe('?sort=GivenName')
    expect(screen.queryByText('Name contains: Ada')).not.toBeInTheDocument()
    expect(screen.getByRole('button', { name: 'Filter' })).toHaveFocus()
  })

  it('adds a second filter and keeps the first one, and "Any" removes only the second one', async () => {
    const user = userEvent.setup()
    let query = new URLSearchParams()
    server.use(
      http.get('/api/v1/people', ({ request }) => {
        query = new URL(request.url).searchParams
        return HttpResponse.json(getPeople(request, query.has('HasUser') ? 11 : 12))
      }),
    )
    renderPage(<People {...pageProps(['people.read'])} />, '/people?nameContains=Ada')
    expect(await screen.findByText('1-10 of 12')).toBeInTheDocument()

    await user.click(screen.getByRole('button', { name: 'Filter, 1 active' }))
    const filterBy = screen.getByRole('combobox', { name: 'Filter by' })
    expect(filterBy).toHaveDisplayValue('Name contains') // always starts with the first one
    await user.selectOptions(filterBy, 'Has a user')
    expect(filterBy).toHaveFocus()
    expect(screen.getByRole('combobox', { name: 'Has a user' })).toHaveDisplayValue('Any')
    await user.selectOptions(screen.getByRole('combobox', { name: 'Has a user' }), 'No')
    await user.click(screen.getByRole('button', { name: 'Apply' }))

    expect(await screen.findByText('1-10 of 11')).toBeInTheDocument()
    expect([query.get('NameContains'), query.get('HasUser')]).toEqual(['Ada', 'false'])
    expect(window.location.search).toBe('?nameContains=Ada&hasUser=false')
    expect(screen.getByRole('button', { name: 'Filter, 2 active' })).toHaveFocus()
    expect(within(screen.getByRole('list', { name: 'Active filters' })).getAllByRole('listitem').map((x) => x.textContent)).toEqual(['Name contains: Ada', 'Has a user: No'])

    await user.click(screen.getByRole('button', { name: 'Filter, 2 active' }))
    await user.selectOptions(screen.getByRole('combobox', { name: 'Filter by' }), 'Has a user')
    expect(screen.getByRole('combobox', { name: 'Has a user' })).toHaveDisplayValue('No')
    await user.selectOptions(screen.getByRole('combobox', { name: 'Has a user' }), 'Any')
    await user.click(screen.getByRole('button', { name: 'Apply' }))

    expect(await screen.findByText('1-10 of 12')).toBeInTheDocument()
    expect(query.has('HasUser')).toBe(false)
    expect(window.location.search).toBe('?nameContains=Ada')
  })

  it('filters by when a person was created, in the time zone of the dates in the list, and asks the api again when that changes', async () => {
    const user = userEvent.setup()
    const requests: (string | null)[][] = []
    server.use(
      http.get('/api/v1/people', ({ request }) => {
        const query = new URL(request.url).searchParams
        requests.push(['CreatedOnMin', 'CreatedOnMax', 'ModifiedOnMax'].map((name) => query.get(name)))
        return HttpResponse.json(getPeople(request, 12))
      }),
    )
    function PeopleOfUser() {
      const [timeZone, setTimeZone] = useState('Asia/Kolkata')
      return (
        <DateFormats value={createDateFormats({ locale: 'en-US', timeZone })}>
          <button onClick={() => setTimeZone('Asia/Tokyo')}>Move to Tokyo</button>
          <People {...pageProps(['people.read'])} />
        </DateFormats>
      )
    }
    renderPage(<PeopleOfUser />, '/people?createdOnMax=2026-12-09&modifiedOnMax=2026-12-09T14:30&page=2')
    expect(await screen.findByText('11-12 of 12')).toBeInTheDocument()
    expect(requests).toEqual([[null, '2026-12-09T18:29:59.9999999Z', '2026-12-09T09:00:59.9999999Z']])

    await user.click(screen.getByRole('button', { name: 'Filter, 2 active' }))
    await user.selectOptions(screen.getByRole('combobox', { name: 'Filter by' }), 'Created from')
    await user.type(screen.getByLabelText('Created from'), '2026-12-01')
    await user.type(screen.getByLabelText('Time (optional)'), '14:30')
    await user.click(screen.getByRole('button', { name: 'Apply' }))

    expect(await screen.findByText('1-10 of 12')).toBeInTheDocument()
    expect(requests.at(-1)).toEqual(['2026-12-01T09:00:00.000Z', '2026-12-09T18:29:59.9999999Z', '2026-12-09T09:00:59.9999999Z'])
    expect(new URLSearchParams(window.location.search).get('createdOnMin')).toBe('2026-12-01T14:30')
    expect(within(screen.getByRole('list', { name: 'Active filters' })).getAllByRole('listitem').map((x) => x.textContent)).toEqual(['Created from: 12/01/2026, 02:30 PM', 'Created until: 12/09/2026', 'Modified until: 12/09/2026, 02:30 PM'])

    await user.click(screen.getByRole('button', { name: 'Move to Tokyo' }))

    await vi.waitFor(() => expect(requests.at(-1)).toEqual(['2026-12-01T05:30:00.000Z', '2026-12-09T14:59:59.9999999Z', '2026-12-09T05:30:59.9999999Z']))
    expect(screen.getByText('Created until: 12/09/2026')).toBeInTheDocument()
  })

  it('keeps the other filter when one of two badges is removed', async () => {
    const user = userEvent.setup()
    server.use(http.get('/api/v1/people', ({ request }) => HttpResponse.json(getPeople(request, 12))))
    renderPage(<People {...pageProps(['people.read'])} />, '/people?nameContains=Ada&hasUser=false')
    await screen.findByText('1-10 of 12')

    await user.click(screen.getByRole('button', { name: 'Remove filter Has a user: No' }))

    expect(window.location.search).toBe('?nameContains=Ada')
    expect(screen.getByRole('button', { name: 'Filter, 1 active' })).toHaveFocus()
  })

  it('offers "Clear all" from two filters, which moves the focus to the filter button', async () => {
    const user = userEvent.setup()
    server.use(http.get('/api/v1/people', ({ request }) => HttpResponse.json(getPeople(request, 12))))
    renderPage(<People {...pageProps(['people.read'])} />, '/people?nameContains=Ada&hasUser=true&sort=GivenName')
    await screen.findByText('1-10 of 12')

    await user.click(screen.getByRole('button', { name: 'Clear all' }))

    expect(window.location.search).toBe('?sort=GivenName')
    expect(screen.queryByRole('list', { name: 'Active filters' })).not.toBeInTheDocument()
    expect(screen.getByRole('button', { name: 'Filter' })).toHaveFocus()

    await user.click(screen.getByRole('button', { name: 'Filter' }))
    await user.keyboard('Ada{Enter}')

    expect(screen.getByRole('button', { name: 'Remove filter Name contains: Ada' })).toBeInTheDocument()
    expect(screen.queryByRole('button', { name: 'Clear all' })).not.toBeInTheDocument() // the same as the one badge
  })

  it('moves the focus to the filter button when going back removes the badge that has it', async () => {
    const user = userEvent.setup()
    server.use(http.get('/api/v1/people', ({ request }) => HttpResponse.json(getPeople(request, 12))))
    renderPage(<People {...pageProps(['people.read'])} />, '/people')
    await user.click(await screen.findByRole('button', { name: 'Filter' }))
    await user.keyboard('Ada{Enter}')
    screen.getByRole('button', { name: 'Remove filter Name contains: Ada' }).focus()

    await go('back')

    expect(screen.queryByText('Name contains: Ada')).not.toBeInTheDocument()
    expect(screen.getByRole('button', { name: 'Filter' })).toHaveFocus()
  })

  it('shows the list of the address, with its filter as a badge', async () => {
    let query = new URLSearchParams()
    server.use(
      http.get('/api/v1/people', ({ request }) => {
        query = new URL(request.url).searchParams
        return HttpResponse.json(getPeople(request, 30))
      }),
    )

    renderPage(<People {...pageProps(['people.read'])} />, '/people?nameContains=Ada&sort=-CreatedOn&page=2')

    expect(await screen.findByText('11-20 of 30')).toBeInTheDocument()
    expect(screen.getByText('Name contains: Ada')).toBeInTheDocument()
    expect(screen.getByRole('table', { name: 'Sorted by Created (descending)' })).toBeInTheDocument()
    expect([query.get('NameContains'), query.get('OrderBy'), query.get('Asc'), query.get('StartIndex')]).toEqual(['Ada', 'CreatedOn', 'false', '10'])
  })

  it('puts filters, order and page in the address, and shows the previous list again when going back', async () => {
    const user = userEvent.setup()
    const names: (string | null)[] = []
    server.use(
      http.get('/api/v1/people', ({ request }) => {
        const name = new URL(request.url).searchParams.get('NameContains')
        names.push(name)
        return HttpResponse.json(getPeople(request, name ? 11 : 12))
      }),
    )
    renderPage(<People {...pageProps(['people.read'])} />, '/people')
    await user.click(await screen.findByRole('button', { name: 'Given name' }))
    await user.click(screen.getByRole('button', { name: 'Next' }))
    expect(await screen.findByText('11-12 of 12')).toBeInTheDocument()
    await user.click(screen.getByRole('button', { name: 'Filter' }))
    await user.keyboard('Zoë{Enter}')
    expect(await screen.findByText('1-10 of 11')).toBeInTheDocument()
    expect(window.location.search).toBe('?nameContains=Zo%C3%AB&sort=GivenName')

    await go('back')

    expect(await screen.findByText('11-12 of 12')).toBeInTheDocument()
    expect(window.location.search).toBe('?sort=GivenName&page=2')
    expect(screen.queryByText('Name contains: Zoë')).not.toBeInTheDocument()
    expect(screen.getByRole('columnheader', { name: 'Given name' })).toHaveAttribute('aria-sort', 'ascending')
    expect(names.at(-1)).toBeNull()

    await go('forward')

    expect(await screen.findByText('1-10 of 11')).toBeInTheDocument()
    expect(screen.getByText('Name contains: Zoë')).toBeInTheDocument()
  })

  it('shows the value of the address when going back while the panel is open', async () => {
    const user = userEvent.setup()
    server.use(http.get('/api/v1/people', ({ request }) => HttpResponse.json(getPeople(request, 12))))
    renderPage(<People {...pageProps(['people.read'])} />, '/people?nameContains=Ada')
    await user.click(await screen.findByRole('button', { name: 'Filter, 1 active' }))
    await user.clear(screen.getByRole('searchbox'))
    await user.keyboard('Grace{Enter}')
    await user.click(screen.getByRole('button', { name: 'Filter, 1 active' }))
    expect(screen.getByRole('searchbox')).toHaveValue('Grace')

    await go('back')

    expect(screen.getByRole('searchbox')).toHaveValue('Ada')
  })

  it('shows the day and time of the address when going back while the panel is open, and Escape still closes it', async () => {
    const user = userEvent.setup()
    server.use(http.get('/api/v1/people', ({ request }) => HttpResponse.json(getPeople(request, 12))))
    renderPage(<DateFormats value={createDateFormats({ locale: 'en-US' })}><People {...pageProps(['people.read'])} /></DateFormats>, '/people?createdOnMin=2026-12-09T14:30')
    await user.click(await screen.findByRole('button', { name: 'Remove filter Created from: 12/09/2026, 02:30 PM' }))
    await user.click(screen.getByRole('button', { name: 'Filter' }))
    await user.selectOptions(screen.getByRole('combobox', { name: 'Filter by' }), 'Created from')
    await user.type(screen.getByLabelText('Created from'), '2026-01-01') // not applied

    await go('back')

    expect(screen.getByLabelText('Created from')).toHaveValue('2026-12-09')
    expect(screen.getByLabelText('Time (optional)')).toHaveValue('14:30')
    expect(screen.getByRole('button', { name: 'Filter, 1 active' })).toHaveFocus()
    await user.keyboard('{Escape}')
    expect(screen.queryByRole('search')).not.toBeInTheDocument()
  })

  it('does not add a step to the back button when the same filter is applied again', async () => {
    const user = userEvent.setup()
    server.use(http.get('/api/v1/people', ({ request }) => HttpResponse.json(getPeople(request, 12))))
    renderPage(<People {...pageProps(['people.read'])} />, '/people')

    await user.click(await screen.findByRole('button', { name: 'Filter' }))
    await user.keyboard('Ada{Enter}')
    await user.click(screen.getByRole('button', { name: 'Filter, 1 active' }))
    await user.keyboard('{Enter}')
    await go('back')

    expect(window.location.search).toBe('')
    expect(screen.queryByText('Name contains: Ada')).not.toBeInTheDocument()
  })

  it.each([
    [12, '11-12 of 12', '?page=2'],
    [10, '1-10 of 10', ''],
  ])('goes to the last page when the page is past the end of the %i people', async (total, status, search) => {
    server.use(http.get('/api/v1/people', ({ request }) => HttpResponse.json(getPeople(request, total))))

    renderPage(<People {...pageProps(['people.read'])} />, '/people?page=3')

    expect(await screen.findByText(status)).toBeInTheDocument()
    expect(window.location.search).toBe(search)
    expect(screen.getByRole('button', { name: 'Next' })).toBeDisabled()
  })

  it('goes to the first page when the page is past the end of an empty list', async () => {
    server.use(http.get('/api/v1/people', ({ request }) => HttpResponse.json(getPeople(request, 0))))

    renderPage(<People {...pageProps(['people.read'])} />, '/people?page=3')

    expect(await screen.findByText('No people yet')).toBeInTheDocument()
    expect(window.location.search).toBe('')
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
    expect(screen.getByRole('button', { name: 'Next' })).toBeInTheDocument() // not shown as an empty list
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

    await user.click(await screen.findByRole('button', { name: 'Filter' }))
    await user.keyboard('Zoë Ørsted{Enter}')

    await vi.waitFor(() => expect(url).toContain('NameContains=Zo%C3%AB+%C3%98rsted'))
  })

  it('says so when no people match the filters, and clears them, without saying why the list is empty before that is known', async () => {
    const user = userEvent.setup()
    let release = () => {}
    const gate = new Promise<void>((resolve) => (release = resolve))
    server.use(
      http.get('/api/v1/people', async ({ request }) => {
        if (new URL(request.url).searchParams.has('NameContains')) return HttpResponse.json(getPeople(request, 0))
        await gate
        return HttpResponse.json(getPeople(request, 12))
      }),
    )
    renderPage(<People {...pageProps(['people.read'])} />, '/people?nameContains=Atlantis&sort=GivenName')

    expect(await screen.findByText('No people match your filters')).toHaveRole('status')
    expect(screen.queryByRole('table')).not.toBeInTheDocument()
    expect(screen.queryByRole('button', { name: 'Next' })).not.toBeInTheDocument()
    expect(screen.getByRole('combobox', { name: 'Sort by' })).toBeInTheDocument() // stays, so that it doesn't move

    await user.click(screen.getByRole('button', { name: 'Clear filters' }))

    expect(screen.getByRole('button', { name: 'Filter' })).toHaveFocus()
    expect(screen.getByText('Loading...')).toBeInTheDocument()
    expect(screen.getByRole('status')).toBeEmptyDOMElement()
    expect(screen.queryByRole('button', { name: 'Clear filters' })).not.toBeInTheDocument()

    release()

    expect(await screen.findByText('1-10 of 12')).toBeInTheDocument()
    expect(screen.queryByText('Loading...')).not.toBeInTheDocument()
    expect(window.location.search).toBe('?sort=GivenName')
  })

  it('says so when there are no people yet, with nothing to clear', async () => {
    server.use(http.get('/api/v1/people', () => HttpResponse.json({ items: [], startIndex: 0, totalCount: 0 })))

    renderPage(<People {...pageProps(['people.read'])} />)

    expect(await screen.findByText('No people yet')).toHaveRole('status')
    expect(screen.queryByRole('table')).not.toBeInTheDocument()
    expect(screen.queryByRole('button', { name: 'Clear filters' })).not.toBeInTheDocument()
  })

  it.each([
    ['Given name', 'button'],
    ['Next', 'button'],
    ['Per page', 'combobox'],
  ])('moves the focus to the filter button when going back to a list without results removes "%s", which has it', async (name, role) => {
    const user = userEvent.setup()
    server.use(
      http.get('/api/v1/people', ({ request }) => HttpResponse.json(getPeople(request, new URL(request.url).searchParams.has('NameContains') ? 0 : 12))),
    )
    renderPage(<People {...pageProps(['people.read'])} />, '/people?nameContains=Atlantis')
    await user.click(await screen.findByRole('button', { name: 'Clear filters' }))
    const control = await screen.findByRole(role, { name })
    control.focus()

    await go('back')

    expect(await screen.findByText('No people match your filters')).toBeInTheDocument()
    expect(control).not.toBeInTheDocument()
    expect(screen.getByRole('button', { name: 'Filter, 1 active' })).toHaveFocus()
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
