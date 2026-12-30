import { fireEvent, render, screen } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import { http, HttpResponse } from 'msw'
import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest'
import { problemTypes } from '../api'
import { RegisterUser } from '../api-rules'
import { server } from '../test/server'
import { answer, askApi, startSystem, status } from '../test/systemMode'
import { Register } from './Register'

const suggest = (username?: string) => http.get('/api/v1/me/username-suggestion', () => HttpResponse.json({ username }))
const suggestionText = /We filled in a name from your login/
const isTaken = (name: string) => HttpResponse.json({ detail: `A user with username '${name}' already exists`, type: problemTypes.usernameExists }, { status: 409 })
const field = () => screen.getByLabelText('Username')
const registerButton = () => screen.getByRole('button', { name: 'Register' })

// registers everyone whose name isn't taken; returns what was sent
function recordRegistrations(taken: string[] = []) {
  const bodies: { username: string }[] = []
  server.use(
    http.post<never, { username: string }>('/api/v1/me', async ({ request }) => {
      const body = await request.json()
      bodies.push(body)
      return taken.includes(body.username) ? isTaken(body.username) : HttpResponse.json({}, { status: 201 })
    }),
  )
  return bodies
}

// waits for the answer with the suggestion
async function renderForm(onRegistered = vi.fn()) {
  render(<Register onRegistered={onRegistered} />)
  await screen.findByLabelText('Username')
  return onRegistered
}

describe('Register', () => {
  beforeEach(() => server.use(suggest())) // none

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
    await renderForm(onRegistered)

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
    await renderForm(onRegistered)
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
    await renderForm()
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
    await renderForm()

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
    await renderForm()

    await user.type(screen.getByLabelText('Username'), keys)

    expect(screen.getByRole('alert')).toHaveTextContent(error)
    expect(screen.getByLabelText('Username')).toHaveFocus()
  })

  it('removes the general message of an earlier Save when the form refuses the next one', async () => {
    const user = userEvent.setup()
    server.use(http.post('/api/v1/me', () => HttpResponse.json({ title: 'Something is wrong.' }, { status: 500 })))
    await renderForm()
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
    await renderForm()

    await user.type(screen.getByLabelText('Username'), 'grace.hopper{Enter}')

    expect(await screen.findByRole('alert')).toHaveTextContent('The server could not be reached')
    expect(screen.getByLabelText('Username')).toBeValid()
    expect(screen.getByRole('button', { name: 'Register' })).toBeEnabled()
  })

  it('fills in the suggestion, and sends it unchanged', async () => {
    const user = userEvent.setup()
    const bodies = recordRegistrations()
    server.use(suggest('jane.doe'))
    render(<Register onRegistered={vi.fn()} />)
    const heading = screen.getByRole('heading', { name: 'Register' })
    expect(screen.getByText('Loading...')).toBeInTheDocument()
    expect(screen.queryByRole('textbox')).not.toBeInTheDocument()

    expect(await screen.findByLabelText('Username')).toHaveValue('jane.doe')
    expect(screen.getByText(/^Choose a username to finish creating your account. Other users can see it. We filled in a name from your login. Change it if you don't want others to know it.$/)).toBeInTheDocument()
    expect(screen.queryByText('Loading...')).not.toBeInTheDocument()
    expect(screen.getByRole('heading', { name: 'Register' })).toBe(heading) // App can have moved the focus to it
    await user.click(registerButton())

    await vi.waitFor(() => expect(bodies).toEqual([expect.objectContaining({ username: 'jane.doe' })]))
  })

  it('sends another name than the suggestion', async () => {
    const user = userEvent.setup()
    const bodies = recordRegistrations()
    server.use(suggest('jane.doe'))
    await renderForm()

    await user.clear(field())
    await user.type(field(), 'my.own.name{Enter}')

    await vi.waitFor(() => expect(bodies).toEqual([expect.objectContaining({ username: 'my.own.name' })]))
    expect(screen.getByText(suggestionText)).toBeInTheDocument() // also when the name was changed
  })

  it.each([
    ['there is no suggestion', () => HttpResponse.json({})],
    ['the suggestion is empty', () => HttpResponse.json({ username: null })],
    ['the api has an error', () => HttpResponse.json({}, { status: 500 })],
    ['the token does not say who it is', () => HttpResponse.json({}, { status: 403 })],
    ['the server can not be reached', () => HttpResponse.error()],
  ])('has an empty field and no message when %s', async (_, respond) => {
    server.use(http.get('/api/v1/me/username-suggestion', respond))
    await renderForm()

    expect(field()).toHaveValue('')
    expect(field()).toHaveFocus()
    expect(screen.getByText('Choose a username to finish creating your account. Other users can see it.')).toBeInTheDocument()
    expect(screen.queryByText(suggestionText)).not.toBeInTheDocument()
    expect(screen.queryByRole('alert')).not.toBeInTheDocument()
  })

  it('does not use a suggestion that arrives when the form is already there', async () => {
    let count = 0
    await startSystem(
      http.get('/api/v1/me/username-suggestion', () => {
        count++
        return answer({ username: 'jane.doe' })
      }),
    )
    status.mode = 'Down'
    await renderForm()
    expect(count).toBe(0) // refused

    status.mode = 'Normal'
    await askApi() // then what was refused is loaded again
    await vi.waitFor(() => expect(count).toBe(1))
    await askApi()

    expect(field()).toHaveValue('')
    expect(screen.queryByText(suggestionText)).not.toBeInTheDocument()
  })

  // a browser takes the focus from a button that gets disabled; jsdom doesn't, so this starts in the field
  it('gives the focus to Register when the answer is not about the username', async () => {
    const user = userEvent.setup()
    server.use(
      suggest('jane.doe'),
      http.post('/api/v1/me', () => HttpResponse.json({ title: 'Something is wrong.' }, { status: 500 })),
    )
    await renderForm()

    await user.type(field(), '{Enter}')

    expect(await screen.findByText('Something is wrong.')).toBeInTheDocument()
    expect(registerButton()).toHaveFocus()
  })

  it('does not give the focus to a field with a suggestion, so that Enter alone never registers someone', async () => {
    const user = userEvent.setup()
    const bodies = recordRegistrations()
    server.use(suggest('jane.doe'))
    await renderForm()

    expect(document.body).toHaveFocus()
    await user.keyboard('{Enter}')

    expect(registerButton()).toBeEnabled() // it is disabled while registering
    expect(bodies).toEqual([])
  })

  describe('when the name is taken', () => {
    it.each([
      ['the suggestion', 'jane.doe', undefined],
      ['a typed name', undefined, 'jane.doe'],
    ])('offers the same name with a number for %s', async (_, suggestion, typed) => {
      const user = userEvent.setup()
      vi.spyOn(Math, 'random').mockReturnValue(0.482135)
      const onRegistered = vi.fn()
      const bodies = recordRegistrations(['jane.doe'])
      server.use(suggest(suggestion))
      await renderForm(onRegistered)
      if (typed) await user.type(field(), typed)
      expect(screen.queryByRole('button', { name: /^Use/ })).not.toBeInTheDocument()

      await user.click(registerButton())
      const button = await screen.findByRole('button', { name: 'Use jane.doe.48213' })
      expect(screen.getByRole('alert')).toHaveTextContent("A user with username 'jane.doe' already exists")
      expect(screen.getByRole('alert').compareDocumentPosition(button)).toBe(Node.DOCUMENT_POSITION_FOLLOWING)
      expect(field()).toHaveFocus()
      await user.click(button)

      expect(field()).toHaveValue('jane.doe.48213')
      expect(field()).toHaveFocus()
      expect(field()).toBeValid()
      expect(button).not.toBeInTheDocument()
      expect(screen.queryByRole('alert')).not.toBeInTheDocument()
      expect(bodies).toHaveLength(1) // the person still has to register
      expect(onRegistered).not.toHaveBeenCalled()

      await user.click(registerButton())
      await vi.waitFor(() => expect(onRegistered).toHaveBeenCalledOnce())
      expect(bodies.map((x) => x.username)).toEqual(['jane.doe', 'jane.doe.48213'])
    })

    it.each([
      ['another number', 'jane.doe.48213', 'jane.doe.00007'],
      ['a number after one of another length', 'jane.doe.1234', 'jane.doe.1234.00007'],
      ['a number after digits without a dot', 'jane12345', 'jane12345.00007'],
      ['only the part that fits', 'a'.repeat(100), `${'a'.repeat(94)}.00007`],
      ['no separator where it was cut', `${'a'.repeat(93)}.bbbbbb`, `${'a'.repeat(93)}.00007`],
      ['the longest name with another number', `${'a'.repeat(94)}.48213`, `${'a'.repeat(94)}.00007`],
    ])('offers %s for %s', async (_, name, expected) => {
      const user = userEvent.setup()
      vi.spyOn(Math, 'random').mockReturnValue(0.000075)
      recordRegistrations([name])
      server.use(suggest(name))
      await renderForm()

      await user.click(registerButton())
      await user.click(await screen.findByRole('button', { name: `Use ${expected}` }))

      expect(field()).toHaveValue(expected)
      expect(field()).toBeValid() // the rules of the api
      expect(expected.length).toBeLessThanOrEqual(RegisterUser.username.maxLength)
      expect(expected).toMatch(new RegExp(RegisterUser.username.pattern))
    })

    it('offers another number when that name is taken too', async () => {
      const user = userEvent.setup()
      const random = vi.spyOn(Math, 'random').mockReturnValue(0.482135)
      const bodies = recordRegistrations(['jane.doe', 'jane.doe.48213'])
      server.use(suggest('jane.doe'))
      const onRegistered = await renderForm()

      await user.click(registerButton())
      await user.click(await screen.findByRole('button', { name: 'Use jane.doe.48213' }))
      random.mockReturnValue(0.999995)
      await user.click(registerButton())
      await user.click(await screen.findByRole('button', { name: 'Use jane.doe.99999' }))
      expect(screen.queryByRole('button', { name: /^Use/ })).not.toBeInTheDocument()
      await user.click(registerButton())

      await vi.waitFor(() => expect(onRegistered).toHaveBeenCalledOnce())
      expect(bodies.map((x) => x.username)).toEqual(['jane.doe', 'jane.doe.48213', 'jane.doe.99999'])
    })

    it('offers the same number until the next answer, and only while the field has the refused name', async () => {
      const user = userEvent.setup()
      recordRegistrations(['jane.doe'])
      server.use(suggest('jane.doe'))
      await renderForm()
      await user.click(registerButton())
      const { textContent } = await screen.findByRole('button', { name: /^Use jane\.doe\.\d{5}$/ })

      await user.type(field(), '2')
      expect(screen.queryByRole('button', { name: /^Use/ })).not.toBeInTheDocument()

      await user.type(field(), '{Backspace}')
      expect(screen.getByRole('button', { name: /^Use/ })).toHaveTextContent(textContent)
    })

    it('does not register when Enter is held down on the button', async () => {
      const user = userEvent.setup()
      const bodies = recordRegistrations(['jane.doe'])
      server.use(suggest('jane.doe'))
      await renderForm()
      await user.click(registerButton())
      await user.click(await screen.findByRole('button', { name: /^Use/ }))
      expect(field()).toHaveFocus()

      // a prevented keydown doesn't submit the form
      expect(fireEvent.keyDown(field(), { key: 'Enter', repeat: true })).toBe(false)
      expect(fireEvent.keyDown(field(), { key: 'a', repeat: true })).toBe(true)
      expect(bodies).toHaveLength(1)
      await user.keyboard('{Enter}')
      await vi.waitFor(() => expect(bodies).toHaveLength(2))
    })

    it('no longer offers it when the same name then fails for another reason', async () => {
      const user = userEvent.setup()
      recordRegistrations(['jane.doe'])
      server.use(suggest('jane.doe'))
      await renderForm()
      await user.click(registerButton())
      expect(await screen.findByRole('button', { name: /^Use/ })).toBeInTheDocument()

      server.use(http.post('/api/v1/me', () => HttpResponse.json({ title: 'Something is wrong.' }, { status: 500 })))
      await user.click(registerButton())

      expect(await screen.findByText('Something is wrong.')).toBeInTheDocument()
      expect(screen.queryByRole('button', { name: /^Use/ })).not.toBeInTheDocument()
    })

    it.each([
      ['the login is already registered', { detail: 'This login is already registered', type: 'urn:problem-type:already-registered' }, 409],
      ['the name is not valid', { errors: { Username: ['Invalid.'] } }, 400],
    ])('offers nothing when %s', async (_, problem, statusCode) => {
      const user = userEvent.setup()
      server.use(suggest('jane.doe'), http.post('/api/v1/me', () => HttpResponse.json(problem, { status: statusCode })))
      await renderForm()

      await user.click(registerButton())

      expect(await screen.findByRole('alert')).toBeInTheDocument()
      expect(screen.queryByRole('button', { name: /^Use/ })).not.toBeInTheDocument()
    })
  })

  describe('while the system is read-only', () => {
    const cannotRegister = /^You can't register at the moment/

    // the site remembers the mode, also in the next test
    afterEach(async () => {
      status.mode = 'Normal'
      await askApi()
    })

    it.each([
      ['the field without a suggestion', undefined, () => field()],
      ['the heading with a suggestion', 'jane.doe', () => screen.getByRole('heading', { name: 'Register' })],
    ])('says so to someone who did nothing yet, and gives the focus to %s after "Try again"', async (_, suggestion, getFocused) => {
      const user = userEvent.setup()
      await startSystem(http.get('/api/v1/me/username-suggestion', () => answer({ username: suggestion })))
      status.mode = 'ReadOnly'
      render(<Register onRegistered={() => void askApi()} />)
      const heading = screen.getByRole('heading', { name: 'Register' })

      expect(await screen.findByText(cannotRegister)).toBeInTheDocument()
      expect(screen.queryByRole('textbox')).not.toBeInTheDocument()
      await user.click(screen.getByRole('button', { name: 'Try again' }))
      expect(screen.getByRole('button', { name: 'Try again' })).toHaveFocus()

      status.mode = 'Normal'
      await user.click(screen.getByRole('button', { name: 'Try again' }))
      expect(await screen.findByLabelText('Username')).toHaveValue(suggestion ?? '')
      expect(getFocused()).toHaveFocus()
      expect(screen.getByRole('heading', { name: 'Register' })).toBe(heading)
    })

    it('keeps the form when only Register was clicked before, and says that nothing was saved', async () => {
      const user = userEvent.setup()
      await startSystem(http.get('/api/v1/me/username-suggestion', () => answer({ username: 'jane.doe' })))
      await renderForm()
      const input = field()

      status.mode = 'ReadOnly'
      await user.click(registerButton())

      expect(await screen.findByRole('alert')).toHaveTextContent('Not saved: the site is read-only at the moment. What you typed stays here, so you can save it later.')
      expect(field()).toBe(input)
      expect(field()).toHaveValue('jane.doe')
      expect(screen.queryByText(cannotRegister)).not.toBeInTheDocument()
    })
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
    await renderForm(onRegistered)

    await user.type(screen.getByLabelText('Username'), 'grace.hopper')
    await user.click(screen.getByRole('button', { name: 'Register' }))

    expect(screen.getByRole('button', { name: 'Register' })).toBeDisabled()
    sendResponse()
    await vi.waitFor(() => expect(onRegistered).toHaveBeenCalledOnce())
  })
})
