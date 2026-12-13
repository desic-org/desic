import { act, render, screen } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import { describe, expect, it, vi } from 'vitest'
import { ApiError } from '../api'
import { person } from '../test/data'
import { PersonForm } from './PersonForm'

function renderForm(onSave = vi.fn().mockResolvedValue(undefined), onCancel = vi.fn()) {
  render(<PersonForm name="Edit" person={person} providerDescription="From your identity provider" onSave={onSave} onCancel={onCancel} />)
  return { onSave, onCancel }
}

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
