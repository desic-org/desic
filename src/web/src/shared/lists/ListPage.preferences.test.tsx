import { screen, waitFor } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import { http, HttpResponse } from 'msw'
import { describe, expect, it } from 'vitest'
import type { ListPreference } from '../../api'
import { People } from '../../people/People'
import { getPeople, pageProps } from '../../test/data'
import { go, renderPage } from '../../test/renderPage'
import { server } from '../../test/server'

// shows the list of 112 people at an address, for a user who chose this before; returns which people it asks for (start+count), and what it saves
function start(address: string, saved?: Partial<ListPreference>) {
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
  renderPage(<People {...pageProps(['people.read'])} />, address, { lists: saved ? [{ addedColumns: [], hiddenColumns: [], list: 'people', ...saved }] : [] })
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
