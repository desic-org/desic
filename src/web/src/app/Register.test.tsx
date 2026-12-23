import { render, screen } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import { http, HttpResponse } from 'msw'
import { afterEach, describe, expect, it, vi } from 'vitest'
import { server } from '../test/server'
import { Register } from './Register'

describe('Register', () => {
  afterEach(() => {
    vi.restoreAllMocks()
  })

  it('sends the locale and time zone of the browser', async () => {
    const user = userEvent.setup()
    let body: unknown
    server.use(
      http.post('/api/v1/me', async ({ request }) => {
        body = await request.json()
        return HttpResponse.json({}, { status: 201 })
      }),
    )
    const onRegistered = vi.fn()
    vi.spyOn(navigator, 'language', 'get').mockReturnValue('nl-NL')
    render(<Register onRegistered={onRegistered} />)

    await user.type(screen.getByLabelText('Username'), 'ada.l{Enter}')

    await vi.waitFor(() => expect(onRegistered).toHaveBeenCalledOnce())
    expect(body).toEqual({ locale: 'nl-NL', timeZone: Intl.DateTimeFormat().resolvedOptions().timeZone, username: 'ada.l' })
  })

  it('shows why the username was rejected, and allows another try', async () => {
    const user = userEvent.setup()
    const onRegistered = vi.fn()
    server.use(
      http.post('/api/v1/me', () => HttpResponse.json({ detail: 'The username is taken' }, { status: 409 }), { once: true }),
      http.post('/api/v1/me', () => HttpResponse.json({}, { status: 201 })),
    )
    render(<Register onRegistered={onRegistered} />)
    expect(screen.getByText('* Required')).toBeInTheDocument()
    expect(screen.getByLabelText('Username')).toBeRequired()

    await user.type(screen.getByLabelText('Username'), 'taken')
    await user.click(screen.getByRole('button', { name: 'Register' }))

    expect(await screen.findByRole('alert')).toHaveTextContent('The username is taken')
    const username = screen.getByLabelText('Username')
    expect(username).toHaveValue('taken')
    expect(username).toBeInvalid()
    expect(username).toHaveAccessibleDescription('At least 5 characters: letters, digits, and . _ - between them The username is taken')
    expect(username).toHaveFocus()
    expect(onRegistered).not.toHaveBeenCalled()

    await user.type(username, '2')
    expect(screen.queryByRole('alert')).not.toBeInTheDocument()
    expect(username).toBeValid()

    await user.click(screen.getByRole('button', { name: 'Register' }))

    await vi.waitFor(() => expect(onRegistered).toHaveBeenCalledOnce())
    expect(screen.queryByRole('alert')).not.toBeInTheDocument()
    expect(username).toBeValid()
  })

  it('shows an error that comes after the username was changed while saving', async () => {
    const user = userEvent.setup()
    let respond: () => void = () => {}
    server.use(
      http.post('/api/v1/me', async () => {
        await new Promise<void>((resolve) => (respond = resolve))
        return HttpResponse.json({ detail: 'The username is taken' }, { status: 409 })
      }),
    )
    render(<Register onRegistered={vi.fn()} />)
    const started = respond
    await user.type(screen.getByLabelText('Username'), 'ada.l{Enter}')
    await vi.waitFor(() => expect(respond).not.toBe(started))
    await user.type(screen.getByLabelText('Username'), 'x')

    respond()

    expect(await screen.findByRole('alert')).toHaveTextContent('The username is taken')
  })

  it('shows validation errors at the field', async () => {
    const user = userEvent.setup()
    server.use(http.post('/api/v1/me', () => HttpResponse.json({ errors: { Username: ['Too short.', 'Invalid.'] } }, { status: 400 })))
    render(<Register onRegistered={vi.fn()} />)

    await user.type(screen.getByLabelText('Username'), 'ada.l{Enter}')

    expect(await screen.findByRole('alert')).toHaveTextContent('Too short. Invalid.')
    expect(screen.getByLabelText('Username')).toBeInvalid()
    expect(screen.getByLabelText('Username')).toHaveAccessibleDescription('At least 5 characters: letters, digits, and . _ - between them Too short. Invalid.')
  })

  it.each([
    ['{Enter}', 'Enter a username'],
    ['ada{Enter}', 'Username must have at least 5 characters'],
    ['ada l', 'Username can only have letters (a-z), digits, and . _ - between them'],
    ['a'.repeat(101), 'Username can have at most 100 characters'],
  ])('says what is wrong with %s without asking the api', async (keys, error) => {
    const user = userEvent.setup()
    render(<Register onRegistered={vi.fn()} />)

    await user.type(screen.getByLabelText('Username'), keys)

    expect(screen.getByRole('alert')).toHaveTextContent(error)
    expect(screen.getByLabelText('Username')).toHaveFocus()
  })

  it('removes the general message of an earlier Save when the form refuses the next one', async () => {
    const user = userEvent.setup()
    server.use(http.post('/api/v1/me', () => HttpResponse.json({ title: 'Something is wrong.' }, { status: 500 })))
    render(<Register onRegistered={vi.fn()} />)
    await user.type(screen.getByLabelText('Username'), 'ada.l{Enter}')
    expect(await screen.findByRole('alert')).toHaveTextContent('Something is wrong.')

    await user.clear(screen.getByLabelText('Username'))
    await user.keyboard('{Enter}')

    expect(screen.getByRole('alert')).toHaveTextContent('Enter a username')
    await user.keyboard('ada.l{Enter}')
    expect(await screen.findByRole('alert')).toHaveTextContent('Something is wrong.') // of this Save
  })

  it('does not blame the field for other errors', async () => {
    const user = userEvent.setup()
    server.use(http.post('/api/v1/me', () => HttpResponse.error()))
    render(<Register onRegistered={vi.fn()} />)

    await user.type(screen.getByLabelText('Username'), 'grace.hopper{Enter}')

    expect(await screen.findByRole('alert')).toHaveTextContent('The server could not be reached')
    expect(screen.getByLabelText('Username')).toBeValid()
    expect(screen.getByRole('button', { name: 'Register' })).toBeEnabled()
  })

  it('can only be submitted once at a time', async () => {
    const user = userEvent.setup()
    let sendResponse = () => {}
    const waiting = new Promise<void>((resolve) => (sendResponse = resolve))
    const onRegistered = vi.fn()
    server.use(
      http.post('/api/v1/me', async () => {
        await waiting
        return HttpResponse.json({}, { status: 201 })
      }),
    )
    render(<Register onRegistered={onRegistered} />)

    await user.type(screen.getByLabelText('Username'), 'grace.hopper')
    await user.click(screen.getByRole('button', { name: 'Register' }))

    expect(screen.getByRole('button', { name: 'Register' })).toBeDisabled()
    sendResponse()
    await vi.waitFor(() => expect(onRegistered).toHaveBeenCalledOnce())
  })
})
