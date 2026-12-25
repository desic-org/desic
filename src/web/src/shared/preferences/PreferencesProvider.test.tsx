import { fireEvent, screen, waitFor } from '@testing-library/react'
import { http, HttpResponse } from 'msw'
import { afterEach, describe, expect, it, vi } from 'vitest'
import type { UserPreferences } from '../../api'
import { MyPreferences } from '../../profile/MyPreferences'
import { renderPage } from '../../test/renderPage'
import { server } from '../../test/server'
import { useListPreference } from './preferences'

// chooses the page size of a list
function PageSize({ list }: { list: string }) {
  const { change, preference } = useListPreference(`/v1/${list}`)
  return <input aria-label={list} value={preference.pageSize ?? ''} onChange={(event) => change({ pageSize: Number(event.target.value) })} />
}

// the requests wait until the test answers them, one after the other; each is noted as its theme and main color, as its list and page size, or as Reset
function start(preferences?: UserPreferences) {
  const requests: string[] = []
  const answers: ((response: Response) => void)[] = []
  const wait = (request: string) => {
    requests.push(request)
    return new Promise<Response>((resolve) => answers.push(resolve))
  }
  server.use(
    http.put('/api/v1/me/preferences/appearance', async ({ request }) => {
      const { mainColor, theme } = (await request.json()) as { mainColor: string; theme: string }
      return wait(`${theme} ${mainColor}`)
    }),
    http.put('/api/v1/me/preferences/lists/:list', async ({ params, request }) => wait(`${String(params.list)} ${((await request.json()) as { pageSize: number }).pageSize}`)),
    http.delete('/api/v1/me/preferences', () => wait('Reset')),
  )
  renderPage(
    <>
      <MyPreferences />
      <PageSize list="people" />
      <PageSize list="entity-types" />
    </>,
    '/profile/preferences',
    preferences,
  )

  let count = 0 // how many are answered
  return {
    // waits for the next request, and checks which one it is, and that no other one is sent before it is answered
    answer: async (expected: string, status = 204, detail = 'Not today') => {
      await waitFor(() => expect(requests.length).toBeGreaterThan(count))
      expect(requests.slice(count)).toEqual([expected])
      answers[count++](status === 204 ? new HttpResponse(null, { status }) : HttpResponse.json({ detail }, { status }))
    },
    // also not a little later
    expectNoMore: async () => {
      await new Promise((resolve) => setTimeout(resolve, 30))
      expect(requests.slice(count)).toEqual([])
    },
    requests,
  }
}

const theme = () => screen.getByRole('combobox', { name: 'Theme' })
const mainColor = () => screen.getByRole('combobox', { name: 'Main color' })
const pageSize = (list: string) => screen.getByRole('textbox', { name: list })
const choose = (element: HTMLElement, value: string) => fireEvent.change(element, { target: { value } })
const tryAgain = () => screen.findByRole('button', { name: 'Try again' })
const expectSaved = () => waitFor(() => expect(screen.queryByRole('alert')).not.toBeInTheDocument())

function confirmReset() {
  fireEvent.click(screen.getByRole('button', { name: 'Reset all preferences' }))
  fireEvent.click(screen.getByRole('button', { name: 'Reset' }))
}
const expectResetDone = () => waitFor(() => expect(screen.getByRole('button', { name: 'Reset all preferences' })).toBeInTheDocument())

describe('PreferencesProvider', () => {
  afterEach(() => {
    vi.restoreAllMocks()
  })

  it('sends one request at a time, and only the last of several quick choices', async () => {
    const { answer, expectNoMore, requests } = start()

    choose(theme(), 'Dark')
    await waitFor(() => expect(requests).toHaveLength(1))
    choose(theme(), 'Light')
    choose(mainColor(), 'Purple')
    choose(mainColor(), 'Teal')
    choose(mainColor(), 'Green')

    await answer('Dark Blue')
    await answer('Light Green')
    await expectNoMore()
    expect(document.documentElement.dataset).toMatchObject({ mainColor: 'green', theme: 'light' })
  })

  it.each([
    [500, 'Your preferences are not saved. Not today Try again'],
    [409, 'Your preferences are not saved. Not today Try again'],
    [401, 'Your preferences are not saved. Your session has ended. Sign in again'],
  ])('keeps a choice that could not be saved (%i), and says so', async (status, message) => {
    const { answer } = start()

    choose(theme(), 'Dark')
    await answer('Dark Blue', status)

    expect(await screen.findByRole('alert')).toHaveTextContent(message)
    expect(theme()).toHaveValue('Dark')
    expect(document.documentElement.dataset.theme).toBe('dark')
  })

  it('saves it with "Try again", also after it failed again, or with the next choice', async () => {
    const { answer, expectNoMore } = start()

    choose(theme(), 'Dark')
    await answer('Dark Blue', 500)
    fireEvent.click(await tryAgain())
    await answer('Dark Blue', 500, 'Still not')
    await waitFor(() => expect(screen.getByRole('alert')).toHaveTextContent('Still not')) // one message
    fireEvent.click(await tryAgain())
    await answer('Dark Blue')
    await expectSaved()

    choose(theme(), 'Light')
    await answer('Light Blue', 500)
    await tryAgain()
    choose(mainColor(), 'Teal')
    await answer('Light Teal')
    await expectSaved()
    await expectNoMore()
  })

  it('also saves the others while one keeps failing, and tries everything again that failed', async () => {
    const { answer, expectNoMore } = start()

    choose(pageSize('people'), '25')
    await answer('people 25', 500)
    await tryAgain()
    choose(pageSize('entity-types'), '50')
    await answer('entity-types 50')
    choose(theme(), 'Dark')
    await answer('Dark Blue', 500)
    await expectNoMore()

    expect(screen.getAllByRole('alert')).toHaveLength(1)
    fireEvent.click(await tryAgain())
    await answer('people 25')
    await answer('Dark Blue')
    await expectSaved()
    await expectNoMore()
    expect(pageSize('people')).toHaveValue('25')
    expect(pageSize('entity-types')).toHaveValue('50')
  })

  it('only sends the last choice for each list, in the order in which they were chosen first', async () => {
    const { answer, expectNoMore, requests } = start()

    choose(theme(), 'Dark')
    await waitFor(() => expect(requests).toHaveLength(1))
    choose(pageSize('people'), '25')
    choose(pageSize('entity-types'), '50')
    choose(pageSize('people'), '100')

    await answer('Dark Blue')
    await answer('people 100')
    await answer('entity-types 50')
    await expectNoMore()
  })

  it('resets every list, except one that is chosen during the reset', async () => {
    const lists = ['people', 'entity-types'].map((list) => ({ addedColumns: [], hiddenColumns: [], list, pageSize: 25 }))
    const { answer, expectNoMore } = start({ appearance: { mainColor: 'Teal', theme: 'Dark' }, lists })
    expect(pageSize('people')).toHaveValue('25')

    confirmReset()
    choose(pageSize('entity-types'), '100')
    await answer('Reset')

    await answer('entity-types 100')
    await expectNoMore()
    expect(pageSize('people')).toHaveValue('')
    expect(pageSize('entity-types')).toHaveValue('100')
    expect(theme()).toHaveValue('System')
  })

  it('never sends an older choice with "Try again" while a newer one is on its way', async () => {
    const { answer, expectNoMore } = start()

    choose(theme(), 'Dark')
    await answer('Dark Blue', 500)
    const button = await tryAgain()
    choose(theme(), 'Light')
    fireEvent.click(button)
    fireEvent.click(button)

    await answer('Light Blue')
    await expectSaved()
    await expectNoMore()
    expect(theme()).toHaveValue('Light')
  })

  it.each([204, 500])('keeps what is chosen during a reset (%i), and saves it after that', async (status) => {
    const { answer, expectNoMore } = start({ appearance: { mainColor: 'Teal', theme: 'Dark' }, lists: [] })

    confirmReset()
    choose(theme(), 'Light')
    await answer('Reset', status)

    await answer('Light Teal') // both are sent together, so the color that was visible at that moment stays too
    await expectNoMore()
    expect(theme()).toHaveValue('Light')
    expect(mainColor()).toHaveValue('Teal')
  })

  it('resets after a choice that is still being saved', async () => {
    const { answer, expectNoMore } = start()

    choose(theme(), 'Dark')
    choose(mainColor(), 'Teal')
    confirmReset()
    await answer('Dark Teal')
    await answer('Reset')

    await expectResetDone()
    expect(theme()).toHaveValue('System')
    expect(mainColor()).toHaveValue('Blue')
    await expectNoMore()
  })

  it('forgets with a reset that a choice could not be saved, but not when the reset fails too', async () => {
    const { answer } = start()
    choose(theme(), 'Dark')
    await answer('Dark Blue', 500, 'No choices today')
    await tryAgain()

    confirmReset()
    await answer('Reset', 500, 'No reset today')
    await waitFor(() => expect(screen.getAllByRole('alert').map((x) => x.textContent)).toEqual(['Your preferences are not saved. No choices today Try again', 'No reset today ']))
    expect(theme()).toHaveValue('Dark')

    fireEvent.click(screen.getByRole('button', { name: 'Reset' }))
    await answer('Reset')
    await expectSaved()
    expect(theme()).toHaveValue('System')
  })

  it.each(['Sepia', 'constructor', 7, null])('shows the default instead of a value that this version does not know (%s), and can still save the other one', async (unknown) => {
    const { answer } = start({ appearance: { mainColor: 'Teal', theme: unknown }, lists: [] } as never)
    expect(theme()).toHaveValue('System')
    expect({ ...document.documentElement.dataset }).toEqual({ mainColor: 'teal' })
    expect({ ...localStorage }).toEqual({ mainColor: 'teal' })

    choose(mainColor(), 'Purple')
    await answer('System Purple')
  })

  it('shows the default instead of a main color that this version does not know', async () => {
    const { answer } = start({ appearance: { mainColor: 'Pink', theme: 'Dark' }, lists: [] } as never)
    expect(mainColor()).toHaveValue('Blue')
    expect({ ...document.documentElement.dataset }).toEqual({ theme: 'dark' })

    choose(theme(), 'Light')
    await answer('Light Blue')
  })

  it('replaces what the browser showed last, e.g. for someone else', () => {
    localStorage.setItem('theme', 'dark')
    localStorage.setItem('mainColor', 'green')
    Object.assign(document.documentElement.dataset, { mainColor: 'green', theme: 'dark' }) // as public/theme.js does

    start({ appearance: { mainColor: 'Teal', theme: 'System' }, lists: [] })

    expect({ ...document.documentElement.dataset }).toEqual({ mainColor: 'teal' })
    expect({ ...localStorage }).toEqual({ mainColor: 'teal' })
  })

  it('also works in a browser that refuses to store anything', async () => {
    vi.spyOn(window, 'localStorage', 'get').mockImplementation(() => {
      throw new DOMException('Denied', 'SecurityError')
    })
    const { answer } = start({ appearance: { mainColor: 'Teal', theme: 'System' }, lists: [] })

    choose(theme(), 'Dark')
    await answer('Dark Teal')

    expect({ ...document.documentElement.dataset }).toEqual({ mainColor: 'teal', theme: 'dark' })
  })
})
