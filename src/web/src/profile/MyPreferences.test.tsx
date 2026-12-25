import { screen, waitFor, within } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import { http, HttpResponse } from 'msw'
import { describe, expect, it } from 'vitest'
import type { UserPreferences } from '../api'
import { renderPage } from '../test/renderPage'
import { server } from '../test/server'
import { MyPreferences } from './MyPreferences'

// renders the page, and returns the requests that it sends, each as its method, the last part of its address, and its body
function start(preferences?: UserPreferences, resetStatus = 204) {
  const requests: string[] = []
  server.use(
    http.put('/api/v1/me/preferences/appearance', async ({ request }) => {
      requests.push(`PUT appearance ${await request.text()}`)
      return new HttpResponse(null, { status: 204 })
    }),
    http.delete('/api/v1/me/preferences', () => {
      requests.push('DELETE')
      return resetStatus === 204 ? new HttpResponse(null, { status: 204 }) : HttpResponse.json({ detail: 'No reset today' }, { status: resetStatus })
    }),
  )
  renderPage(<MyPreferences />, '/profile/preferences', preferences)
  return requests
}

const theme = () => screen.getByRole('combobox', { name: 'Theme' })
const mainColor = () => screen.getByRole('combobox', { name: 'Main color' })
const resetButton = () => screen.getByRole('button', { name: 'Reset all preferences' })

function expectLook(look: { mainColor?: string; theme?: string }) {
  expect({ ...document.documentElement.dataset }).toEqual(look)
  expect({ ...localStorage }).toEqual(look) // the copy for the next page
}

describe('MyPreferences', () => {
  it('starts with the defaults for someone who never chose anything, below the profile', () => {
    const requests = start()

    expect(screen.getByRole('heading', { name: 'Preferences', level: 1 })).toBeInTheDocument()
    expect(within(screen.getByRole('navigation', { name: 'Breadcrumb' })).getByRole('link', { name: 'Profile' })).toHaveAttribute('href', '/profile')
    expect(theme()).toHaveDisplayValue('Same as my system')
    expect(within(theme()).getAllByRole('option').map((x) => x.textContent)).toEqual(['Same as my system', 'Light', 'Dark'])
    expect(mainColor()).toHaveDisplayValue('Blue')
    expect(within(mainColor()).getAllByRole('option').map((x) => x.textContent)).toEqual(['Blue', 'Purple', 'Teal', 'Green'])
    expectLook({})
    expect(requests).toEqual([])
  })

  it('shows and saves each choice right away, together with the other one', async () => {
    const user = userEvent.setup()
    const requests = start({ appearance: { mainColor: 'Purple', theme: 'Light' }, lists: [] })
    expect(theme()).toHaveValue('Light')
    expect(mainColor()).toHaveValue('Purple')
    expectLook({ mainColor: 'purple', theme: 'light' })

    await user.selectOptions(theme(), 'Dark')
    expectLook({ mainColor: 'purple', theme: 'dark' })
    await waitFor(() => expect(requests).toEqual(['PUT appearance {"mainColor":"Purple","theme":"Dark"}']))
    await user.selectOptions(mainColor(), 'Green')
    expectLook({ mainColor: 'green', theme: 'dark' })
    await waitFor(() => expect(requests[1]).toBe('PUT appearance {"mainColor":"Green","theme":"Dark"}'))
    await user.selectOptions(theme(), 'Same as my system')
    await user.selectOptions(mainColor(), 'Blue')
    expectLook({}) // the defaults leave nothing in the browser
    expect(screen.queryByRole('alert')).not.toBeInTheDocument()
  })

  it('resets after a question, and leaves nothing in the browser', async () => {
    const user = userEvent.setup()
    const requests = start({ appearance: { mainColor: 'Teal', theme: 'Dark' }, lists: [] })

    await user.click(resetButton())
    expect(screen.getByText(/^Reset all preferences\?/)).toHaveFocus()
    await user.click(screen.getByRole('button', { name: 'Cancel' }))
    expect(resetButton()).toHaveFocus()
    expect(requests).toEqual([])
    expectLook({ mainColor: 'teal', theme: 'dark' })

    await user.click(resetButton())
    await user.click(screen.getByRole('button', { name: 'Reset' }))
    await waitFor(() => expect(screen.getByRole('heading', { name: 'Preferences', level: 1 })).toHaveFocus())
    expect(requests).toEqual(['DELETE'])
    expect(theme()).toHaveValue('System')
    expect(mainColor()).toHaveValue('Blue')
    expectLook({})
    expect(resetButton()).toBeInTheDocument()
  })

  it('keeps everything when the reset fails, and says why', async () => {
    const user = userEvent.setup()
    start({ appearance: { mainColor: 'Teal', theme: 'Dark' }, lists: [] }, 409)

    await user.click(resetButton())
    await user.click(screen.getByRole('button', { name: 'Reset' }))

    expect(await screen.findByRole('alert')).toHaveTextContent(/^No reset today$/)
    expect(screen.getByRole('button', { name: 'Reset' })).toBeEnabled()
    expect(theme()).toHaveValue('Dark')
    expectLook({ mainColor: 'teal', theme: 'dark' })
  })
})
