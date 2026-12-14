import { act, render, screen } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import { describe, expect, it, vi } from 'vitest'
import { ApiError, type Person } from '../api'
import { person } from '../test/data'
import { PersonForm } from './PersonForm'

function renderForm(onSave = vi.fn().mockResolvedValue(undefined), onCancel = vi.fn(), value: Person | null = person) {
  render(<PersonForm name="Edit" person={value ?? undefined} providerDescription="From your identity provider" onSave={onSave} onCancel={onCancel} />)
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
    await user.type(screen.getByLabelText('Locale'), 'en-GB')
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

  it('tells that someone else changed the item, and keeps the values', async () => {
    const user = userEvent.setup()
    renderForm(vi.fn().mockRejectedValue(new ApiError(412, {})))

    await user.type(screen.getByLabelText('Locale'), 'en')
    await user.click(screen.getByRole('button', { name: 'Save' }))

    expect(await screen.findByRole('alert')).toHaveTextContent('Someone else changed this in the meantime. Reload to see their changes.')
    expect(screen.getByLabelText('Locale')).toHaveValue('en')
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
    await user.type(screen.getByLabelText('Locale'), 'en')

    await user.click(screen.getByRole('button', { name: 'Save' }))

    expect(await screen.findByRole('alert')).toHaveTextContent(message)
    expect(screen.getByLabelText('Locale')).toHaveValue('en')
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

    expect(screen.getAllByRole('textbox')).toEqual(['Given name', 'Family name', 'Display name', 'Locale', 'Time zone'].map((name) => screen.getByLabelText(name)))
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
    await type('Locale', 'en')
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
