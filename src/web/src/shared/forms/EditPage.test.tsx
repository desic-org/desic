import { act, screen } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import { http, HttpResponse } from 'msw'
import { Link, Route, Routes } from 'react-router'
import { beforeEach, describe, expect, it, vi } from 'vitest'
import { getUrl, putApi, type Person } from '../../api'
import { PersonForm, type PersonValues } from '../../people/PersonForm'
import { choiceLists, person } from '../../test/data'
import { renderPage } from '../../test/renderPage'
import { server } from '../../test/server'
import { EditPage } from './EditPage'

beforeEach(() => server.use(...choiceLists)) // for the form of a person

// a person as the real api keeps it: a change needs the current version, and creates another one
function usePerson() {
  const state = { etag: 1, gate: Promise.resolve(), person, sent: [] as (string | null)[] }
  const respond = () => HttpResponse.json(state.person, { headers: { ETag: `"${state.etag}"` } })
  server.use(
    http.get('/api/v1/people/2', async () => {
      await state.gate // replaced to see what is shown while loading
      return respond()
    }),
    http.put('/api/v1/people/2', async ({ request }) => {
      state.sent.push(request.headers.get('If-Match'))
      if (state.sent.at(-1) !== `"${state.etag}"`) return HttpResponse.json({}, { status: 412 })
      state.person = { ...state.person, ...((await request.json()) as PersonValues) }
      state.etag++
      return respond()
    }),
  )
  return state
}

function renderEditPage() {
  const onSaved = vi.fn()
  const page = (
    <EditPage<Person, PersonValues>
      heading="Edit person"
      onSaved={onSaved}
      parent="/people/2"
      path={(item) => <p>Path of {item?.displayName ?? 'Person'}</p>}
      save={(body, etag) => putApi('/v1/people/{id}', { id: '2' }, body, etag)}
      url={getUrl('/v1/people/{id}', { path: { id: '2' } })}
    >
      {({ item, ...form }) => <PersonForm name="Edit person" noValue="Not set" person={item} providerDescription="" {...form} />}
    </EditPage>
  )
  renderPage(
    <>
      <Link to="/other">Other</Link>
      <Routes>
        <Route path="/people/2/edit" element={page} />
        <Route path="/people/2" element={<h1>Details</h1>} />
        <Route path="/other" element={<h1>Other page</h1>} />
      </Routes>
    </>,
    '/people/2/edit',
  )
  return onSaved
}

describe('EditPage', () => {
  it('saves with the ETag, reports the saved item and returns to the parent', async () => {
    const user = userEvent.setup()
    const state = usePerson()
    const onSaved = renderEditPage()

    expect(screen.getByRole('heading', { name: 'Edit person' })).toBeInTheDocument() // before the item is loaded
    expect(screen.getByText('Path of Person')).toBeInTheDocument()
    expect(screen.getByText('Loading...')).toBeInTheDocument()
    await user.type(await screen.findByLabelText('Given name'), 'Augusta')
    expect(screen.getByText('Path of Ada Lovelace')).toBeInTheDocument()
    expect(screen.queryByText('Loading...')).not.toBeInTheDocument()
    await user.click(screen.getByRole('button', { name: 'Save' }))

    expect(await screen.findByRole('heading', { name: 'Details' })).toBeInTheDocument()
    expect(state.sent).toEqual(['"1"'])
    expect(state.person.givenName).toBe('Augusta')
    expect(onSaved).toHaveBeenCalledExactlyOnceWith(state.person)
  })

  it('returns to the parent without saving when it is cancelled', async () => {
    const user = userEvent.setup()
    const state = usePerson()
    const onSaved = renderEditPage()

    await user.type(await screen.findByLabelText('Given name'), 'Augusta')
    await user.click(screen.getByRole('button', { name: 'Cancel' }))

    expect(screen.getByRole('heading', { name: 'Details' })).toBeInTheDocument()
    expect(state.sent).toEqual([])
    expect(onSaved).not.toHaveBeenCalled()
  })

  it('keeps the form with what was typed after an error, and can save again', async () => {
    const user = userEvent.setup()
    const state = usePerson()
    server.use(http.put('/api/v1/people/2', () => HttpResponse.json({ detail: 'Only administrators can change an administrator' }, { status: 403 }), { once: true }))
    const onSaved = renderEditPage()

    await user.type(await screen.findByLabelText('Given name'), 'Augusta')
    await user.click(screen.getByRole('button', { name: 'Save' }))

    expect(await screen.findByRole('alert')).toHaveTextContent('Only administrators can change an administrator')
    expect(screen.getByLabelText('Given name')).toHaveValue('Augusta')
    expect(window.location.pathname).toBe('/people/2/edit')
    expect(onSaved).not.toHaveBeenCalled()

    await user.click(screen.getByRole('button', { name: 'Save' }))

    expect(await screen.findByRole('heading', { name: 'Details' })).toBeInTheDocument()
    expect(state.person.givenName).toBe('Augusta')
  })

  it('starts anew with Reload after someone else changed the item, so that their values are shown and the next save has their ETag', async () => {
    const user = userEvent.setup()
    const state = usePerson()
    renderEditPage()

    await user.type(await screen.findByLabelText('Family name'), ' King')
    state.etag = 3
    state.person = { ...person, givenName: 'Changed by someone else' }
    await user.click(screen.getByRole('button', { name: 'Save' }))
    expect(await screen.findByRole('alert')).toHaveTextContent('Someone else changed this')
    let release = () => {}
    state.gate = new Promise((resolve) => (release = resolve))
    await user.click(screen.getByRole('button', { name: 'Reload' }))

    expect(screen.getByRole('heading', { name: 'Edit person' })).toHaveFocus()
    expect(screen.queryByRole('form')).not.toBeInTheDocument() // the old values can't be edited while loading
    release()
    expect(await screen.findByLabelText('Given name')).toHaveValue('Changed by someone else')
    expect(screen.getByLabelText('Family name')).toHaveValue('Lovelace')
    expect(screen.queryByRole('alert')).not.toBeInTheDocument()
    expect(screen.getByRole('heading', { name: 'Edit person' })).toHaveFocus()

    await user.click(screen.getByRole('button', { name: 'Save' }))

    expect(await screen.findByRole('heading', { name: 'Details' })).toBeInTheDocument()
    expect(state.sent).toEqual(['"1"', '"3"'])
    expect(state.person.givenName).toBe('Changed by someone else')
  })

  it('reports an answer that arrives after another page was opened, but stays on that page', async () => {
    const user = userEvent.setup()
    let release = () => {}
    const gate = new Promise<void>((resolve) => (release = resolve))
    usePerson()
    server.use(
      http.put('/api/v1/people/2', async () => {
        await gate
        return HttpResponse.json(person, { headers: { ETag: '"2"' } })
      }),
    )
    const onSaved = renderEditPage()

    await user.click(await screen.findByRole('button', { name: 'Save' }))
    await user.click(screen.getByRole('link', { name: 'Other' }))
    release()

    await vi.waitFor(() => expect(onSaved).toHaveBeenCalledOnce())
    await act(() => Promise.resolve())
    expect(window.location.pathname).toBe('/other')
    expect(screen.getByRole('heading', { name: 'Other page' })).toBeInTheDocument()
  })

  it('can try again when the item could not be loaded', async () => {
    const user = userEvent.setup()
    usePerson()
    server.use(http.get('/api/v1/people/2', () => HttpResponse.json({ title: 'Something is wrong' }, { status: 500 }), { once: true }))
    renderEditPage()

    expect(await screen.findByRole('alert')).toHaveTextContent('Something is wrong')
    expect(screen.queryByRole('form')).not.toBeInTheDocument()
    await user.click(screen.getByRole('button', { name: 'Try again' }))

    expect(await screen.findByRole('form')).toBeInTheDocument()
    expect(screen.getByRole('heading', { name: 'Edit person' })).toHaveFocus()
    expect(screen.queryByRole('alert')).not.toBeInTheDocument()
  })

  it('says so instead of showing the form when the item has no ETag', async () => {
    server.use(http.get('/api/v1/people/2', () => HttpResponse.json(person)))
    renderEditPage()

    expect(await screen.findByRole('alert')).toHaveTextContent('its version is unknown')
    expect(screen.queryByRole('form')).not.toBeInTheDocument()
  })
})
