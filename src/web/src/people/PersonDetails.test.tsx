import { screen, within } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import { http, HttpResponse } from 'msw'
import { Route, Routes } from 'react-router'
import { describe, expect, it, vi } from 'vitest'
import { ItemPages } from '../shared/items/itemPages'
import { deleted, pageProps, person, personWithContactDetails } from '../test/data'
import { renderPage } from '../test/renderPage'
import { server } from '../test/server'
import { PersonDetails } from './PersonDetails'

const all = ['people.update', 'people.read-contact-details', 'people.delete']

function load(body: object = personWithContactDetails, etag: string | null = '"1"') {
  server.use(http.get('/api/v1/people/2', () => HttpResponse.json(body, etag ? { headers: { ETag: etag } } : undefined)))
}

function renderDetails(permissions: string[] = all) {
  return renderPage(
    <ItemPages value={(type, id) => `/${type}/${id}`}>
      <Routes>
        <Route path="/people/:id" element={<PersonDetails {...pageProps(permissions)} />} />
      </Routes>
    </ItemPages>,
    '/people/2',
  )
}

describe('PersonDetails', () => {
  it('shows the person and the contact details', async () => {
    load()

    renderDetails()

    expect(await screen.findByRole('heading', { name: 'Ada Lovelace' })).toBeInTheDocument()
    expect(screen.getByText('Europe/London')).toBeInTheDocument()
    expect(screen.getByText('Created').nextElementSibling?.textContent).toMatch(/ by System$/)
    expect(screen.getByText('Modified').nextElementSibling?.textContent).toMatch(/ by System$/)
    expect(screen.getAllByRole('term').at(-1)).toHaveTextContent(/^Id$/)
    expect(screen.getByText('Id').nextElementSibling?.textContent).toBe(`${person.id} `)
    expect(screen.getByRole('button', { name: 'Copy id' })).toBeInTheDocument()
    const emailTable = within(screen.getByRole('table', { name: 'Email addresses' }))
    expect(emailTable.getAllByRole('columnheader').map((x) => x.textContent)).toEqual(['Email address', 'Primary', 'Verified', 'Source'])
    expect(emailTable.getByRole('row', { name: 'ada@example.com Yes Yes Identity provider' })).toBeInTheDocument()
    expect(emailTable.getByRole('row', { name: 'ada@home.example No No Entered here' })).toBeInTheDocument()
    expect(screen.queryByRole('table', { name: 'Phone numbers' })).not.toBeInTheDocument()
    expect(screen.getByText('None')).toBeInTheDocument()
  })

  it.each([
    ['their names', 'nl-NL', 'America/New_York', ['Dutch (Netherlands)', 'America/New York']],
    ['as they are, when the browser has no name for them', 'en-a', 'Secret/Zone', ['en-a', 'Secret/Zone']],
    ['as not set', null, null, ['Not set', 'Not set']],
  ])('shows the locale and time zone with %s', async (_, locale, timeZone, expected) => {
    load({ ...person, givenName: 'Ada', locale, timeZone })
    renderDetails([])

    const valueOf = async (name: string) => (await screen.findByText(name)).nextElementSibling?.textContent
    expect([await valueOf('Locale'), await valueOf('Time zone')]).toEqual(expected)
  })

  it('names a person without values Unnamed person, and one without a display name by the other names', async () => {
    load({ ...person, displayName: null, givenName: null, familyName: null })
    const first = renderDetails([])
    expect(await screen.findByRole('heading', { name: 'Unnamed person' })).toBeInTheDocument()
    first.unmount()

    load({ ...person, displayName: null, givenName: 'Ada', familyName: 'Lovelace' })
    renderDetails([])
    expect(await screen.findByRole('heading', { name: 'Ada Lovelace' })).toBeInTheDocument()
  })

  it('links to the list in the path', async () => {
    const user = userEvent.setup()
    load()
    renderDetails()

    await screen.findByRole('heading', { name: 'Ada Lovelace' })
    const path = within(screen.getByRole('navigation', { name: 'Breadcrumb' }))
    expect(path.getByText('Ada Lovelace')).toHaveAttribute('aria-current', 'page')
    const link = path.getByRole('link', { name: 'People' })
    expect(link).toHaveAttribute('href', '/people')
    await user.click(link)

    expect(window.location.pathname).toBe('/people')
  })

  it('shows the error of an unknown person, and still goes back', async () => {
    const user = userEvent.setup()
    server.use(http.get('/api/v1/people/2', () => HttpResponse.json({ title: 'Person not found' }, { status: 404 })))
    renderDetails()

    expect(await screen.findByRole('alert')).toHaveTextContent('Person not found')
    await user.click(screen.getByRole('link', { name: 'People' }))

    expect(window.location.pathname).toBe('/people')
  })

  // what can be changed: the links to the forms, and the button to delete
  function visibleActions() {
    return [screen.queryByRole('link', { name: 'Edit' }), screen.queryByRole('link', { name: 'Edit contact details' }), screen.queryByRole('button', { name: 'Delete person' })].flatMap((x) => x?.textContent ?? [])
  }

  it('offers nothing to change without a permission to', async () => {
    load()

    renderDetails(['people.read-contact-details'])

    await screen.findByRole('heading', { name: 'Ada Lovelace' })
    expect(visibleActions()).toEqual([])
    expect(screen.getByText('ada@home.example')).toBeInTheDocument() // what the api returns is shown
  })

  it('offers only to edit the values with people.update', async () => {
    load()

    renderDetails(['people.update'])

    await screen.findByRole('heading', { name: 'Ada Lovelace' })
    expect(visibleActions()).toEqual(['Edit'])
  })

  it('offers the contact details only with both permissions', async () => {
    load()

    renderDetails(['people.read-contact-details', 'people.update'])

    await screen.findByRole('heading', { name: 'Ada Lovelace' })
    expect(visibleActions()).toEqual(['Edit', 'Edit contact details'])
    expect(screen.getByRole('link', { name: 'Edit' })).toHaveAttribute('href', '/people/2/edit')
    expect(screen.getByRole('link', { name: 'Edit contact details' })).toHaveAttribute('href', '/people/2/contact-details/edit')
  })

  it('offers only to delete with people.delete', async () => {
    load()

    renderDetails(['people.delete'])

    await screen.findByRole('heading', { name: 'Ada Lovelace' })
    expect(visibleActions()).toEqual(['Delete person'])
  })

  it('shows no contact details and offers none when the api left them out', async () => {
    load(person)

    renderDetails()

    await screen.findByRole('heading', { name: 'Ada Lovelace' })
    expect(screen.queryByRole('heading', { name: 'Email addresses' })).not.toBeInTheDocument()
    expect(visibleActions()).toEqual(['Edit', 'Delete person'])
  })

  it.each([
    [{}, 'No'],
    [{ userId: '9' }, 'Yes View user'],
  ])('says whether the person has a user with %j', async (values, expected) => {
    load({ ...person, ...values })

    renderDetails()

    expect((await screen.findByText('User')).nextElementSibling?.textContent).toBe(expected)
  })

  // answers like the api: a deleted person, who has an ETag too, is only found when they are asked for; returns what was asked
  function loadDeleted(values: object = {}) {
    const asked: (string | null)[] = []
    server.use(
      http.get('/api/v1/people/2', ({ request }) => {
        const option = new URL(request.url).searchParams.get('Deleted')
        asked.push(option)
        return option === 'Only' ? HttpResponse.json({ ...personWithContactDetails, ...values, deleted }, { headers: { ETag: '"1"' } }) : HttpResponse.json({ detail: 'Not found' }, { status: 404 })
      }),
    )
    return asked
  }

  it('shows a deleted person to who may see them, with when and by whom and their contact details, and offers nothing to change', async () => {
    const asked = loadDeleted()

    renderDetails([...all, 'people.read-deleted'])

    expect(await screen.findByRole('heading', { name: 'Ada Lovelace' })).toBeInTheDocument()
    expect(screen.getByText(/^Deleted on/).textContent).toMatch(/^Deleted on .*2026.* by bob$/)
    expect(screen.getByText('ada@example.com')).toBeInTheDocument()
    expect(visibleActions()).toEqual([])
    expect(screen.queryByRole('alert')).not.toBeInTheDocument()
    expect(asked).toEqual([null, 'Only'])
  })

  it.each([
    [['people.read-deleted'], 'Yes '],
    [['people.read-deleted', 'users.read-deleted'], 'Yes View user'],
  ])('links a deleted person to their user, who is deleted too, only for who may see them (%j)', async (permissions, expected) => {
    loadDeleted({ userId: '9' })

    renderDetails(permissions)

    expect((await screen.findByText('User')).nextElementSibling?.textContent).toBe(expected)
  })

  it('does not ask for a deleted person without the permission', async () => {
    const asked = loadDeleted()

    renderDetails([...all, 'users.read-deleted'])

    expect(await screen.findByRole('alert')).toHaveTextContent('Not found')
    expect(asked).toEqual([null])
  })

  it('does not offer to delete a person who belongs to a user', async () => {
    load({ ...personWithContactDetails, userId: '9' })

    renderDetails()

    await screen.findByRole('heading', { name: 'Ada Lovelace' })
    expect(visibleActions()).toEqual(['Edit', 'Edit contact details'])
  })

  it('does not offer to change without an ETag', async () => {
    load(personWithContactDetails, null)

    renderDetails(['people.update', 'people.read-contact-details'])

    await screen.findByRole('heading', { name: 'Ada Lovelace' })
    expect(visibleActions()).toEqual([])
  })

  it('asks before deleting, moves the focus to the question and back when cancelled', async () => {
    const user = userEvent.setup()
    let deleted = false
    load()
    server.use(http.delete('/api/v1/people/2', () => { deleted = true; return new HttpResponse(null, { status: 204 }) }))
    renderDetails()

    await user.click(await screen.findByRole('button', { name: 'Delete person' }))

    expect(screen.getByText('Delete Ada Lovelace?')).toHaveFocus()
    expect(screen.queryByRole('button', { name: 'Delete person' })).not.toBeInTheDocument()
    await user.click(screen.getByRole('button', { name: 'Cancel' }))

    expect(screen.getByRole('button', { name: 'Delete person' })).toHaveFocus()
    expect(screen.queryByText('Delete Ada Lovelace?')).not.toBeInTheDocument()
    expect(deleted).toBe(false)
  })

  it('deletes the person after the question is confirmed, once even when clicked fast', async () => {
    const user = userEvent.setup()
    let requests = 0
    let answer = () => {}
    const waiting = new Promise<void>((resolve) => (answer = resolve))
    load({ ...person, displayName: null, givenName: 'Ada', familyName: 'Lovelace' })
    server.use(
      http.delete('/api/v1/people/2', async () => {
        requests++
        await waiting
        return new HttpResponse(null, { status: 204 })
      }),
    )
    renderDetails()

    await user.click(await screen.findByRole('button', { name: 'Delete person' }))
    expect(screen.getByText('Delete Ada Lovelace?')).toBeInTheDocument()
    await user.dblClick(screen.getByRole('button', { name: 'Delete' }))
    expect(screen.getByRole('button', { name: 'Delete' })).toBeDisabled()
    expect(screen.getByRole('button', { name: 'Cancel' })).toBeDisabled()

    answer()
    await vi.waitFor(() => expect(window.location.pathname).toBe('/people'))
    expect(requests).toBe(1)
  })

  it('shows the message of the api when the person got a user in the meantime, and lets the user try again', async () => {
    const user = userEvent.setup()
    load()
    server.use(http.delete('/api/v1/people/2', () => HttpResponse.json({ detail: 'The person has a login' }, { status: 409 })))
    renderDetails()

    await user.click(await screen.findByRole('button', { name: 'Delete person' }))
    await user.click(screen.getByRole('button', { name: 'Delete' }))

    expect(await screen.findByRole('alert')).toHaveTextContent('The person has a login')
    expect(screen.getByRole('button', { name: 'Delete' })).toBeEnabled()
    expect(screen.getByRole('button', { name: 'Delete' })).toHaveFocus()
    expect(window.location.pathname).toBe('/people/2')
  })
})
