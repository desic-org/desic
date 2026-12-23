import { act, render, screen } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import { http, HttpResponse } from 'msw'
import { beforeEach, describe, expect, it, vi } from 'vitest'
import { ApiError, type Person } from '../api'
import { choiceLists, person } from '../test/data'
import { server } from '../test/server'
import { PersonForm } from './PersonForm'

beforeEach(() => server.use(...choiceLists))

function renderForm(onSave = vi.fn().mockResolvedValue(undefined), onCancel = vi.fn(), value: Person | null = person) {
  render(<PersonForm name="Edit" noValue="Not set" person={value ?? undefined} providerDescription="From your identity provider" onSave={onSave} onCancel={onCancel} />)
  return { onSave, onCancel }
}

const editable: Person = { ...person, displayNameSource: 'User' }

describe('PersonForm', () => {
  it('shows the values, and does not allow changing those from the identity provider', () => {
    renderForm()

    expect(screen.getByRole('form', { name: 'Edit' })).toBeInTheDocument()
    const displayName = screen.getByLabelText('Display name')
    expect(displayName).toHaveValue('Ada Lovelace')
    expect(displayName).toHaveAttribute('readonly')
    expect(displayName).toHaveAccessibleDescription('From your identity provider')
    expect(screen.getByText('From your identity provider')).toBeVisible()
    expect(screen.getByLabelText('Family name')).not.toHaveAttribute('readonly')
    expect(screen.getByLabelText('Family name')).toHaveAccessibleDescription('')
    expect(screen.getByLabelText('Given name')).toHaveValue('')
    expect(screen.getByLabelText('Locale')).toBeInTheDocument()
    expect(screen.getByLabelText('Time zone')).toHaveValue('Europe/London')
  })

  it('sends empty values as null', async () => {
    const user = userEvent.setup()
    const { onSave } = renderForm()

    await user.clear(screen.getByLabelText('Family name'))
    await user.type(screen.getByLabelText('Locale'), 'english')
    await user.click(await screen.findByRole('option', { name: 'English (United Kingdom)' }))
    await user.click(screen.getByRole('button', { name: 'Save' }))

    expect(onSave).toHaveBeenCalledExactlyOnceWith({ displayName: 'Ada Lovelace', familyName: null, givenName: null, locale: 'en-GB', timeZone: 'Europe/London' })
  })

  it('requires a display name and nothing else', () => {
    renderForm(undefined, undefined, editable)

    expect(screen.getByText('* Required')).toBeInTheDocument()
    expect(screen.getByLabelText('Display name')).toBeRequired()
    for (const name of ['Given name', 'Family name', 'Locale', 'Time zone']) expect(screen.getByLabelText(name)).not.toBeRequired()
  })

  it('does not mark a display name from the identity provider as required, since it can not be filled in', () => {
    renderForm()

    expect(screen.getByLabelText('Display name')).not.toBeRequired()
  })

  it('sends nothing while the display name is empty', async () => {
    const user = userEvent.setup()
    const { onSave } = renderForm(undefined, undefined, editable)
    await user.clear(screen.getByLabelText('Display name'))

    await user.click(screen.getByRole('button', { name: 'Save' }))
    expect(onSave).not.toHaveBeenCalled()

    await user.type(screen.getByLabelText('Display name'), 'Countess Ada')
    await user.click(screen.getByRole('button', { name: 'Save' }))
    expect(onSave).toHaveBeenCalledExactlyOnceWith(expect.objectContaining({ displayName: 'Countess Ada' }))
  })

  it('says what is wrong with a name, also with the suggested display name', async () => {
    const user = userEvent.setup()
    const { onSave } = renderForm(undefined, undefined, null)

    await user.click(screen.getByLabelText('Given name'))
    await user.paste('a'.repeat(100))
    await user.click(screen.getByLabelText('Family name'))
    await user.paste('b'.repeat(100)) // both are right, but not together with the space between them
    expect(screen.getByRole('alert')).toHaveTextContent('Display name can have at most 200 characters')
    expect(screen.getByLabelText('Display name')).toBeInvalid()
    expect(screen.getByLabelText('Family name')).toHaveFocus()

    await user.clear(screen.getByLabelText('Family name'))
    expect(screen.queryByRole('alert')).not.toBeInTheDocument()
    await user.clear(screen.getByLabelText('Given name'))
    await user.paste('A\u200Bda')
    expect(screen.getByLabelText('Given name')).toHaveAccessibleDescription('Given name has a hidden character, probably copied with the text. Type it again')
    await user.click(screen.getByRole('button', { name: 'Save' }))
    expect(onSave).not.toHaveBeenCalled()
  })

  it('removes the general message of an earlier Save when the form refuses the next one', async () => {
    const user = userEvent.setup()
    renderForm(vi.fn().mockRejectedValue(new ApiError(500, { title: 'Something is wrong.' })), undefined, editable)
    await user.click(screen.getByRole('button', { name: 'Save' }))
    expect(await screen.findByRole('alert')).toHaveTextContent('Something is wrong.')

    await user.clear(screen.getByLabelText('Display name'))
    await user.click(screen.getByRole('button', { name: 'Save' }))

    expect(screen.getByRole('alert')).toHaveTextContent('Enter a display name')
    await user.type(screen.getByLabelText('Display name'), 'Ada{Enter}')
    expect(await screen.findByRole('alert')).toHaveTextContent('Something is wrong.') // of this Save
  })

  it('shows validation errors at the field and moves focus there', async () => {
    const user = userEvent.setup()
    renderForm(vi.fn().mockRejectedValue(new ApiError(400, { errors: { Locale: ['Not a locale.'] } })))

    await user.click(screen.getByRole('button', { name: 'Save' }))

    const locale = screen.getByLabelText('Locale')
    expect(await screen.findByRole('alert')).toHaveTextContent('Not a locale.')
    expect(locale).toHaveAccessibleDescription('Not a locale.')
    expect(locale).toHaveFocus()
    expect(screen.getByRole('button', { name: 'Save' })).toBeEnabled()
  })

  it('moves focus to the first of several fields with errors', async () => {
    const user = userEvent.setup()
    renderForm(vi.fn().mockRejectedValue(new ApiError(400, { errors: { TimeZone: ['Unknown.'], GivenName: ['Too long.'] } })))

    await user.click(screen.getByRole('button', { name: 'Save' }))

    await screen.findAllByRole('alert')
    expect(screen.getByLabelText('Given name')).toHaveFocus()
    expect(screen.getByLabelText('Time zone')).toHaveAccessibleDescription('Unknown.')
  })

  it('removes the error of a field when its value is changed, and keeps the others', async () => {
    const user = userEvent.setup()
    renderForm(vi.fn().mockRejectedValue(new ApiError(400, { errors: { GivenName: ['Too long.'], TimeZone: ['Unknown.'] } })))
    await user.type(screen.getByLabelText('Given name'), 'Ada')
    await user.click(screen.getByRole('button', { name: 'Save' }))
    await screen.findAllByRole('alert')
    expect(screen.getByLabelText('Given name')).toHaveAccessibleDescription('Too long.')

    await user.type(screen.getByLabelText('Given name'), 's')
    expect(screen.getByLabelText('Given name')).toBeValid()
    expect(screen.getByRole('alert')).toHaveTextContent('Unknown.')

    const timeZone = screen.getByLabelText('Time zone')
    await user.click(timeZone)
    await user.click(await screen.findByRole('option', { name: /^Asia\/Kolkata/ }))
    expect(timeZone).toBeValid()
    expect(screen.queryByRole('alert')).not.toBeInTheDocument() // also no general message
  })

  it('removes the error of the suggested display name when it follows another name', async () => {
    const user = userEvent.setup()
    render(<PersonForm name="Add person" noValue="Not set" providerDescription="x" onSave={vi.fn().mockRejectedValue(new ApiError(400, { errors: { DisplayName: ['Too long.'] } }))} onCancel={vi.fn()} />)
    await user.type(screen.getByLabelText('Given name'), 'Ada')
    await user.click(screen.getByRole('button', { name: 'Save' }))
    expect(await screen.findByRole('alert')).toHaveTextContent('Too long.')

    await user.type(screen.getByLabelText('Given name'), '{Backspace}')

    expect(screen.getByLabelText('Display name')).toHaveValue('Ad')
    expect(screen.queryByRole('alert')).not.toBeInTheDocument()
  })

  it('shows an error that comes after the field was changed while saving', async () => {
    const user = userEvent.setup()
    let reject: (error: ApiError) => void = () => {}
    renderForm(vi.fn().mockReturnValue(new Promise<void>((_, r) => (reject = r))))
    await user.click(screen.getByRole('button', { name: 'Save' }))
    await user.type(screen.getByLabelText('Given name'), 'Ada')

    reject(new ApiError(400, { errors: { GivenName: ['Not allowed.'] } }))

    expect(await screen.findByRole('alert')).toHaveTextContent('Not allowed.')
  })

  it('tells that someone else changed the item, and keeps the values', async () => {
    const user = userEvent.setup()
    renderForm(vi.fn().mockRejectedValue(new ApiError(412, {})))

    await user.type(screen.getByLabelText('Given name'), 'Grace')
    await user.click(screen.getByRole('button', { name: 'Save' }))

    expect(await screen.findByRole('alert')).toHaveTextContent('Someone else changed this in the meantime. Reload to see their changes.')
    expect(screen.getByLabelText('Given name')).toHaveValue('Grace')
  })

  it('can only be saved once at a time', async () => {
    const user = userEvent.setup()
    let finish = () => {}
    const { onSave } = renderForm(vi.fn(() => new Promise<void>((resolve) => (finish = resolve))))

    await user.click(screen.getByRole('button', { name: 'Save' }))
    expect(screen.getByRole('button', { name: 'Save' })).toBeDisabled()
    await user.click(screen.getByRole('button', { name: 'Save' }))
    finish()
    await act(() => Promise.resolve())

    expect(screen.getByRole('button', { name: 'Save' })).toBeDisabled() // until the page with the form is left
    expect(onSave).toHaveBeenCalledOnce()
  })

  it('can not be cancelled while saving, only after it failed', async () => {
    const user = userEvent.setup()
    let fail: (error: ApiError) => void = () => {}
    const { onCancel } = renderForm(vi.fn(() => new Promise<void>((_, reject) => (fail = reject))))

    await user.click(screen.getByRole('button', { name: 'Save' }))
    expect(screen.getByRole('button', { name: 'Cancel' })).toBeDisabled()
    fail(new ApiError(500, {}))

    await vi.waitFor(() => expect(screen.getByRole('button', { name: 'Cancel' })).toBeEnabled())
    expect(screen.getByRole('button', { name: 'Save' })).toBeEnabled()
    expect(onCancel).not.toHaveBeenCalled()
  })

  it('can be cancelled', async () => {
    const user = userEvent.setup()
    const { onCancel } = renderForm()

    await user.click(screen.getByRole('button', { name: 'Cancel' }))

    expect(onCancel).toHaveBeenCalledOnce()
  })

  it.each([
    ['a 412', new ApiError(412, {}), 'Someone else changed this'],
    ['a network error', new ApiError(0, { title: 'The server could not be reached' }), 'The server could not be reached'],
  ])('keeps the values, and returns the focus to Save after %s', async (_, failure, message) => {
    const user = userEvent.setup()
    renderForm(vi.fn().mockRejectedValue(failure))
    await user.type(screen.getByLabelText('Given name'), 'Grace')

    await user.click(screen.getByRole('button', { name: 'Save' }))

    expect(await screen.findByRole('alert')).toHaveTextContent(message)
    expect(screen.getByLabelText('Given name')).toHaveValue('Grace')
    expect(screen.getByRole('button', { name: 'Save' })).toBeEnabled()
    expect(screen.getByRole('button', { name: 'Save' })).toHaveFocus()
  })
})

describe('PersonForm, the suggested display name', () => {
  const ada: Person = { ...person, displayNameSource: 'User', givenName: 'Ada' } // Ada Lovelace, as her given and family name
  const displayName = () => screen.getByLabelText('Display name')

  async function type(name: string, value: string) {
    const user = userEvent.setup()
    await user.clear(screen.getByLabelText(name))
    if (value) await user.type(screen.getByLabelText(name), value)
  }

  it('comes after the names that it is made of', () => {
    renderForm(undefined, undefined, null)

    expect(screen.getAllByRole('textbox')).toEqual(['Given name', 'Family name', 'Display name'].map((name) => screen.getByLabelText(name)))
  })

  it.each([
    ['a given and a family name', 'Grace', 'Hopper', 'Grace Hopper'],
    ['only a given name', 'Grace', '', 'Grace'],
    ['only a family name', '', 'Hopper', 'Hopper'],
    ['names with spaces around them', ' Grace ', ' Hopper ', 'Grace Hopper'],
  ])('is filled in for a new person with %s', async (_, givenName, familyName, expected) => {
    renderForm(undefined, undefined, null)

    await type('Given name', givenName)
    await type('Family name', familyName)

    expect(displayName()).toHaveValue(expected)
  })

  it.each([
    ['another one', 'Countess Ada'],
    ['the given name', 'Ada'],
  ])('does not replace one that was typed first: %s', async (_, typed) => {
    renderForm(undefined, undefined, null)
    await type('Display name', typed)

    await type('Given name', 'Ada')
    await type('Family name', 'Lovelace')

    expect(displayName()).toHaveValue(typed)
  })

  it('does not replace one that was changed afterwards, until it is emptied', async () => {
    renderForm(undefined, undefined, null)
    await type('Given name', 'Ada')
    await type('Family name', 'Lovelace')
    await type('Display name', 'Countess Ada')

    await type('Family name', 'King')
    expect(displayName()).toHaveValue('Countess Ada')

    await type('Display name', '')
    expect(displayName()).toHaveValue('')
    await userEvent.type(screen.getByLabelText('Locale'), 'english')
    await userEvent.click(await screen.findByRole('option', { name: 'English (United Kingdom)' }))
    expect(displayName()).toHaveValue('') // only a change of the other names fills it in again
    await type('Family name', 'Byron')
    expect(displayName()).toHaveValue('Ada Byron')
  })

  it.each<[string, Partial<Person>, string]>([
    ['follows when the saved one is the given and family name', {}, 'Ada King'],
    ['stays when the saved one is something else', { displayName: 'Countess Ada' }, 'Countess Ada'],
    ['stays when it comes from the identity provider', { displayName: 'Countess Ada', displayNameSource: 'IdentityProvider' }, 'Countess Ada'],
    ['stays when it comes from the identity provider, also when it is the given and family name', { displayNameSource: 'IdentityProvider' }, 'Ada Lovelace'],
  ])('%s', async (_, saved, expected) => {
    renderForm(undefined, undefined, { ...ada, ...saved })

    await type('Family name', 'King')

    expect(displayName()).toHaveValue(expected)
  })

  it('is there when someone without a display name is edited, and is sent with Save', async () => {
    const { onSave } = renderForm(undefined, undefined, { ...ada, displayName: undefined })
    expect(displayName()).toHaveValue('Ada Lovelace')

    await userEvent.click(screen.getByRole('button', { name: 'Save' }))

    expect(onSave).toHaveBeenCalledExactlyOnceWith(expect.objectContaining({ displayName: 'Ada Lovelace' }))
  })

  it('is empty for someone without any name', () => {
    renderForm(undefined, undefined, { ...ada, displayName: undefined, givenName: undefined, familyName: undefined })

    expect(displayName()).toHaveValue('')
  })
})

describe('PersonForm, the lists', () => {
  const save = (user: ReturnType<typeof userEvent.setup>) => user.click(screen.getByRole('button', { name: 'Save' }))

  it('saves the chosen entries, and null for no value', async () => {
    const user = userEvent.setup()
    const { onSave } = renderForm(undefined, undefined, { ...person, locale: 'nl-NL' })
    expect(screen.getByLabelText('Locale')).toHaveValue('Dutch (Netherlands)')

    await user.click(screen.getByLabelText('Locale'))
    await user.click(screen.getByRole('option', { name: 'Not set' }))
    await user.type(screen.getByLabelText('Time zone'), 'india')
    await user.click(await screen.findByRole('option', { name: /Kolkata/ }))
    await save(user)

    expect(onSave).toHaveBeenCalledExactlyOnceWith(expect.objectContaining({ locale: null, timeZone: 'Asia/Kolkata' }))
  })

  it.each([
    ['another name of an entry', 'de', 'German (Germany)', 'Europe/Belfast', 'Europe/London'],
    ['not in the list', 'fr-CA', 'French (Canada)', 'Etc/GMT+5', 'Etc/GMT+5'],
  ])('keeps a saved value that is %s', async (_, locale, localeText, timeZone, timeZoneText) => {
    const user = userEvent.setup()
    const { onSave } = renderForm(undefined, undefined, { ...person, locale, timeZone })
    await user.click(screen.getByLabelText('Time zone'))
    expect(await screen.findByRole('option', { name: new RegExp(timeZoneText.replace('+', '\\+')), selected: true })).toBeInTheDocument()
    expect(screen.getByLabelText('Time zone')).toHaveValue(timeZoneText)
    await user.click(screen.getByLabelText('Locale'))
    expect(await screen.findByRole('option', { name: localeText, selected: true })).toBeInTheDocument()
    expect(screen.getByLabelText('Locale')).toHaveValue(localeText)
    await save(user)

    expect(onSave).toHaveBeenCalledExactlyOnceWith(expect.objectContaining({ locale, timeZone }))
  })

  it('shows a value from the identity provider with its name, without a list', () => {
    renderForm(undefined, undefined, { ...person, locale: 'nl-NL', localeSource: 'IdentityProvider' })
    const locale = screen.getByRole('textbox', { name: 'Locale' })
    expect(locale).toHaveValue('Dutch (Netherlands)')
    expect(locale).toHaveAttribute('readonly')
  })

  it('asks for the complete lists, and not only for their first page', async () => {
    const user = userEvent.setup()
    const page = <T,>(request: Request, items: T[]) => HttpResponse.json({ items: items.slice(0, Number(new URL(request.url).searchParams.get('Count') ?? 50)), startIndex: 0 })
    const zones = Array.from({ length: 60 }, (_, index) => ({ name: `Test/Zone${index}` }))
    server.use(
      http.get('/api/v1/iana-time-zones', ({ request }) => page(request, zones)),
      http.get('/api/v1/cldr-locales', ({ request }) => page(request, [...Array.from({ length: 60 }, () => ({ tag: 'en-a' })), { tag: 'nl-NL' }])),
    )
    renderForm()

    await user.type(screen.getByLabelText('Time zone'), 'zone59')
    expect(await screen.findByRole('option', { name: 'Test/Zone59' })).toBeInTheDocument()
    await user.type(screen.getByLabelText('Locale'), 'dutch')
    expect(await screen.findByRole('option', { name: 'Dutch (Netherlands)' })).toBeInTheDocument()
  })

  it('says that a list is loaded, until it is', async () => {
    const user = userEvent.setup()
    let load = () => {}
    const loaded = new Promise<void>((resolve) => (load = resolve))
    server.use(http.get('/api/v1/iana-time-zones', async () => void (await loaded))) // then the next handler answers
    renderForm()
    await user.click(screen.getByLabelText('Time zone'))
    expect(screen.getByRole('option')).toHaveTextContent('Loading...')
    load()
    expect(await screen.findByRole('option', { name: /Kolkata/ })).toBeInTheDocument()
  })

  it('can still save the other values when a list can not be loaded', async () => {
    const user = userEvent.setup()
    server.use(http.get('/api/v1/iana-time-zones', () => HttpResponse.error()))
    const { onSave } = renderForm()
    await user.click(screen.getByLabelText('Time zone'))
    expect(await screen.findByRole('option', { name: 'The list could not be loaded' })).toBeInTheDocument()
    await user.type(screen.getByLabelText('Given name'), 'Ada')
    await save(user)

    expect(onSave).toHaveBeenCalledExactlyOnceWith(expect.objectContaining({ givenName: 'Ada', timeZone: 'Europe/London' }))
  })
})
