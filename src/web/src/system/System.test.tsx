import { screen, waitFor, within } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import { http } from 'msw'
import { beforeEach, describe, expect, it } from 'vitest'
import App from '../app/App'
import { deleted, userWithPermission } from '../test/data'
import { renderPage } from '../test/renderPage'
import { server } from '../test/server'
import { answer, askApi, startSystem, status } from '../test/systemMode'

let sent: unknown[]

beforeEach(async () => {
  sent = []
  await startSystem(http.get('/api/v1/me', () => answer({ ...userWithPermission, timeZone: 'UTC', permissions: ['countries.read', 'system.manage-mode', 'users.read'] })))
  server.events.removeAllListeners()
  server.events.on('request:start', async ({ request }) => {
    if (request.method === 'PUT') sent.push(await request.clone().json())
  })
})

const mode = () => screen.findByRole('combobox', { name: 'Mode' })
const message = () => screen.getByRole('textbox', { name: 'Message' })
const save = () => screen.getByRole('button', { name: 'Save' })
const choices = () => screen.getAllByRole('option').map((x) => x.textContent)

describe('System', () => {
  it('shows the mode and the message, and by whom they were changed last', async () => {
    Object.assign(status, { message: 'Until 15:00 UTC', modified: deleted })

    renderPage(<App />, '/system')

    expect(await mode()).toHaveValue('Normal')
    expect(screen.getByRole('heading', { name: 'System', level: 1 })).toBeInTheDocument()
    expect(within(screen.getByRole('navigation', { name: 'Main' })).getByRole('link', { name: 'System' })).toHaveAttribute('aria-current', 'page')
    expect(choices()).toEqual(['Normal', 'Read-only: nothing can be changed', 'Down: nobody can use the site'])
    expect(message()).toHaveValue('Until 15:00 UTC')
    expect(message()).toHaveAccessibleDescription(/write nothing internal/)
    expect(screen.getByRole('definition')).toHaveTextContent('12/09/2026, 12:00 PM by bob')
    expect(screen.getByRole('link', { name: 'User bob' })).toHaveAttribute('href', '/users/7')
    expect(screen.queryByText(/configuration/)).not.toBeInTheDocument()
  })

  it('shows no date when nobody ever changed it', async () => {
    renderPage(<App />, '/system')

    expect(await mode()).toHaveValue('Normal')
    expect(message()).toHaveValue('')
    expect(screen.queryByText('Last changed')).not.toBeInTheDocument()
  })

  it('saves the mode and the message, which are visible right away, and moves the focus to the heading', async () => {
    const user = userEvent.setup()
    renderPage(<App />, '/system')

    await user.selectOptions(await mode(), 'ReadOnly')
    await user.type(message(), ' Until 15:00 UTC. ')
    await user.click(save())

    expect(await screen.findByText(/at the moment\. Until 15:00 UTC\.$/)).toBeInTheDocument()
    expect(sent).toEqual([{ message: 'Until 15:00 UTC.', mode: 'ReadOnly' }])
    expect(screen.getByRole('heading', { name: 'System' })).toHaveFocus()

    // only another message, for which the mode doesn't change
    await user.clear(message())
    await user.type(message(), 'Until 17:00 UTC.')
    await user.click(save())

    expect(await screen.findByText(/at the moment\. Until 17:00 UTC\.$/)).toBeInTheDocument()

    await user.selectOptions(await mode(), 'Normal')
    await user.clear(message())
    await user.click(save())

    await waitFor(() => expect(screen.queryByText('Read-only.')).not.toBeInTheDocument())
    expect(sent.slice(1)).toEqual([{ message: 'Until 17:00 UTC.', mode: 'ReadOnly' }, { message: null, mode: 'Normal' }])
    expect(save()).toBeEnabled()
  })

  it('starts anew with the mode of now when someone else changed it in the meantime', async () => {
    const user = userEvent.setup()
    renderPage(<App />, '/system')
    await mode()
    await user.type(message(), 'Not saved yet')
    Object.assign(status, { message: 'Of someone else', mode: 'ReadOnly' })

    await askApi()

    await waitFor(() => expect(message()).toHaveValue('Of someone else'))
    expect(await mode()).toHaveValue('ReadOnly')
    expect(sent).toEqual([])
  })

  it('asks before it takes the site down, and keeps the form when that is cancelled', async () => {
    const user = userEvent.setup()
    renderPage(<App />, '/system')
    await user.selectOptions(await mode(), 'Down')
    await user.type(message(), 'Until 15:00 UTC.')

    await user.click(save())

    const question = screen.getByText("Take the site down? Nobody can use it until someone with your permission changes the mode again. Everyone sees: Until 15:00 UTC.")
    expect(question).toHaveFocus()
    expect(screen.queryByRole('combobox')).not.toBeInTheDocument() // nothing can be changed in the meantime
    await user.click(screen.getByRole('button', { name: 'Cancel' }))
    expect(save()).toHaveFocus()
    expect(await mode()).toHaveValue('Down')
    expect(message()).toHaveValue('Until 15:00 UTC.')
    expect(sent).toEqual([])

    await user.click(save())
    await user.click(screen.getByRole('button', { name: 'Take down' }))
    expect(await screen.findByRole('heading', { name: 'Down for maintenance' })).toBeInTheDocument()
    expect(sent).toEqual([{ message: 'Until 15:00 UTC.', mode: 'Down' }])
  })

  it('keeps the question with the reason when the site could not be taken down', async () => {
    const user = userEvent.setup()
    server.use(http.put('/api/v1/system-status', () => answer({ detail: 'Someone else changed the mode at the same moment' }, { status: 409 })))
    renderPage(<App />, '/system')
    await user.selectOptions(await mode(), 'Down')
    await user.click(save())

    await user.click(screen.getByRole('button', { name: 'Take down' }))

    expect(await screen.findByRole('alert')).toHaveTextContent('Someone else changed the mode at the same moment')
    expect(screen.getByRole('button', { name: 'Take down' })).toHaveFocus()
  })

  it('only offers what the configuration of the server allows', async () => {
    Object.assign(status, { minimumMode: 'ReadOnly', mode: 'ReadOnly' })

    renderPage(<App />, '/system')

    expect(await mode()).toHaveValue('ReadOnly')
    expect(choices()).toEqual(['Read-only: nothing can be changed', 'Down: nobody can use the site'])
    expect(screen.getByText("The configuration of the server doesn't allow a less strict mode.")).toBeInTheDocument()
  })

  it('checks the message before it is sent', async () => {
    const user = userEvent.setup()
    renderPage(<App />, '/system')
    await mode()

    await user.click(message())
    await user.paste('a'.repeat(501))
    await user.click(save())

    expect(screen.getByRole('alert')).toHaveTextContent('Message can have at most 500 characters')
    expect(message()).toHaveFocus()
    expect(sent).toEqual([])
  })

  it.each([
    [409, { detail: 'Someone else changed the mode at the same moment' }, 'Someone else changed the mode at the same moment', 'Save'],
    [400, { errors: { Message: ['Not on one line.'] } }, 'Not on one line.', 'Message'],
  ])('keeps the choice and the message after a %i, and continues at the right place', async (code, problem, text, focused) => {
    const user = userEvent.setup()
    server.use(http.put('/api/v1/system-status', () => answer(problem, { status: code })))
    renderPage(<App />, '/system')
    await user.selectOptions(await mode(), 'ReadOnly')
    await user.type(message(), 'Until 15:00')

    await user.click(save())

    expect(await screen.findByRole('alert')).toHaveTextContent(text)
    expect(await mode()).toHaveValue('ReadOnly')
    expect(message()).toHaveValue('Until 15:00')
    expect(document.activeElement).toBe(focused === 'Save' ? save() : message())
  })

  it('says when the status can not be loaded, and tries again', async () => {
    const user = userEvent.setup()
    server.use(http.get('/api/v1/system-status', () => answer({ title: 'Something is wrong' }, { status: 500 }), { once: true }))
    renderPage(<App />, '/system')

    expect(await screen.findByRole('alert')).toHaveTextContent('Something is wrong')
    await user.click(screen.getByRole('button', { name: 'Try again' }))

    expect(await mode()).toHaveValue('Normal')
  })
})
