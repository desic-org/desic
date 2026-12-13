import { act, render, screen } from '@testing-library/react'
import userEvent, { type UserEvent } from '@testing-library/user-event'
import { describe, expect, it, vi } from 'vitest'
import { ApiError, type Person } from '../api'
import { person } from '../test/data'
import { ContactDetailsForm } from './ContactDetailsForm'

const withContacts: Person = {
  ...person,
  emailAddresses: [
    { address: 'ada@example.com', id: 'e1', isPrimary: true, isVerified: true, source: 'IdentityProvider' },
    { address: 'ada@home.example', id: 'e2', isPrimary: false, isVerified: false, source: 'User' },
  ],
  phoneNumbers: [{ id: 'p1', isPrimary: true, isVerified: false, number: '+441234', source: 'User' }],
}

function renderForm(value: Person = withContacts, onSave = vi.fn().mockResolvedValue(undefined), onCancel = vi.fn()) {
  render(<ContactDetailsForm name="Edit contact details" person={value} providerDescription="From your identity provider" onSave={onSave} onCancel={onCancel} />)
  return { onSave, onCancel }
}

describe('ContactDetailsForm', () => {
  it('shows the rows, with provider rows read-only and without a remove button', () => {
    renderForm()

    const provider = screen.getByLabelText('Email address 1')
    expect(provider).toHaveValue('ada@example.com')
    expect(provider).toHaveAttribute('readonly')
    expect(provider).toHaveAccessibleDescription('From your identity provider')
    expect(screen.queryByRole('button', { name: 'Remove email address 1' })).not.toBeInTheDocument()
    expect(screen.getByLabelText('Email address 2')).not.toHaveAttribute('readonly')
    expect(screen.getByRole('button', { name: 'Remove email address 2' })).toBeInTheDocument()
    expect(screen.getByLabelText('Phone number 1')).toHaveValue('+441234')
    expect(screen.getByRole('radio', { name: 'Primary email address 1' })).toBeChecked()
  })

  it('sends the rows as they are when nothing was changed', async () => {
    const user = userEvent.setup()
    const { onSave } = renderForm()

    await user.click(screen.getByRole('button', { name: 'Save' }))

    expect(onSave).toHaveBeenCalledExactlyOnceWith({
      emailAddresses: [{ address: 'ada@example.com', isPrimary: true }, { address: 'ada@home.example', isPrimary: false }],
      phoneNumbers: [{ number: '+441234', isPrimary: true }],
    })
  })

  it('adds a row, focuses it, and sends it', async () => {
    const user = userEvent.setup()
    const { onSave } = renderForm()

    await user.click(screen.getByRole('button', { name: 'Add phone number' }))
    expect(screen.getByLabelText('Phone number 2')).toHaveFocus()
    await user.keyboard('+449999')
    await user.click(screen.getByRole('button', { name: 'Save' }))

    expect(onSave).toHaveBeenCalledWith(expect.objectContaining({ phoneNumbers: [{ number: '+441234', isPrimary: true }, { number: '+449999', isPrimary: false }] }))
  })

  it('requires the rows that can be edited, not those from the identity provider', () => {
    renderForm()

    expect(screen.getByText('* Required')).toBeInTheDocument()
    expect(screen.getByLabelText('Email address 1')).not.toBeRequired()
    expect(screen.getByLabelText('Email address 2')).toBeRequired()
    expect(screen.getByLabelText('Phone number 1')).toBeRequired()
  })

  it.each([
    ['filled in', (user: UserEvent) => user.type(screen.getByLabelText('Phone number 2'), '+449999'), [{ number: '+441234', isPrimary: true }, { number: '+449999', isPrimary: false }]],
    ['removed', (user: UserEvent) => user.click(screen.getByRole('button', { name: 'Remove phone number 2' })), [{ number: '+441234', isPrimary: true }]],
  ])('sends nothing while a row is empty, until it is %s', async (_, resolve, phoneNumbers) => {
    const user = userEvent.setup()
    const { onSave } = renderForm()
    await user.click(screen.getByRole('button', { name: 'Add phone number' }))

    await user.click(screen.getByRole('button', { name: 'Save' }))
    expect(onSave).not.toHaveBeenCalled()

    await resolve(user)
    await user.click(screen.getByRole('button', { name: 'Save' }))
    expect(onSave).toHaveBeenCalledExactlyOnceWith(expect.objectContaining({ phoneNumbers }))
  })

  it('makes a row added to an empty list primary, and shows None for an empty list', async () => {
    const user = userEvent.setup()
    const { onSave } = renderForm({ ...person })
    expect(screen.getAllByText('None')).toHaveLength(2)

    await user.click(screen.getByRole('button', { name: 'Add email address' }))
    await user.keyboard('new@example.com')
    await user.click(screen.getByRole('button', { name: 'Save' }))

    expect(screen.queryByText('None')).toBeInTheDocument() // the phone numbers
    expect(onSave).toHaveBeenCalledWith({ emailAddresses: [{ address: 'new@example.com', isPrimary: true }], phoneNumbers: [] })
  })

  it('sends empty lists after removing every row of the user', async () => {
    const user = userEvent.setup()
    const { onSave } = renderForm({ ...person, phoneNumbers: withContacts.phoneNumbers })

    await user.click(screen.getByRole('button', { name: 'Remove phone number 1' }))
    expect(screen.getByRole('button', { name: 'Add phone number' })).toHaveFocus()
    await user.click(screen.getByRole('button', { name: 'Save' }))

    expect(onSave).toHaveBeenCalledWith({ emailAddresses: [], phoneNumbers: [] })
  })

  it('keeps typed text with its row and makes another row primary when the primary one is removed', async () => {
    const user = userEvent.setup()
    const { onSave } = renderForm({
      ...person,
      emailAddresses: [
        { address: 'a@example.com', id: 'e1', isPrimary: true, isVerified: false, source: 'User' },
        { address: 'b@example.com', id: 'e2', isPrimary: false, isVerified: false, source: 'User' },
        { address: 'c@example.com', id: 'e3', isPrimary: false, isVerified: false, source: 'User' },
      ],
    })

    await user.type(screen.getByLabelText('Email address 3'), '.uk')
    await user.click(screen.getByRole('button', { name: 'Remove email address 1' }))
    expect(screen.getByLabelText('Email address 2')).toHaveValue('c@example.com.uk')
    await user.click(screen.getByRole('button', { name: 'Save' }))

    expect(onSave).toHaveBeenCalledWith({ emailAddresses: [{ address: 'b@example.com', isPrimary: true }, { address: 'c@example.com.uk', isPrimary: false }], phoneNumbers: [] })
  })

  it('changes the primary row, including to a provider row, with the arrow keys', async () => {
    const user = userEvent.setup()
    const { onSave } = renderForm()

    await user.click(screen.getByRole('radio', { name: 'Primary email address 2' }))
    expect(screen.getByRole('radio', { name: 'Primary email address 1' })).not.toBeChecked()
    await user.keyboard('{ArrowUp}')
    expect(screen.getByRole('radio', { name: 'Primary email address 1' })).toBeChecked()
    await user.keyboard('{ArrowDown}')
    await user.click(screen.getByRole('button', { name: 'Save' }))

    expect(onSave).toHaveBeenCalledWith(expect.objectContaining({ emailAddresses: [{ address: 'ada@example.com', isPrimary: false }, { address: 'ada@home.example', isPrimary: true }] }))
  })

  it('disables the add buttons at 10 rows', async () => {
    const user = userEvent.setup()
    renderForm({ ...person })

    for (let i = 0; i < 10; i++) await user.click(screen.getByRole('button', { name: 'Add email address' }))

    expect(screen.getByRole('button', { name: 'Add email address' })).toBeDisabled()
    expect(screen.getByRole('button', { name: 'Add phone number' })).toBeEnabled()
  })

  it('shows an error at its row and focuses it', async () => {
    const user = userEvent.setup()
    renderForm(
      { ...withContacts, phoneNumbers: [...withContacts.phoneNumbers!, { id: 'p2', isPrimary: false, isVerified: false, number: 'x', source: 'User' }] },
      vi.fn().mockRejectedValue(new ApiError(400, { errors: { 'PhoneNumbers[1].Number': ['Not a phone number.'] } })),
    )

    await user.click(screen.getByRole('button', { name: 'Save' }))

    const second = screen.getByLabelText('Phone number 2')
    expect(await screen.findByRole('alert')).toHaveTextContent('Not a phone number.')
    expect(second).toHaveAccessibleDescription('Not a phone number.')
    expect(second).toHaveFocus()
    expect(screen.getByLabelText('Phone number 1')).toHaveAccessibleDescription('')
    expect(screen.getByRole('button', { name: 'Save' })).toBeEnabled()
  })

  it('keeps the error of a row with that row when an earlier row is removed', async () => {
    const user = userEvent.setup()
    renderForm(
      { ...withContacts, phoneNumbers: [...withContacts.phoneNumbers!, { id: 'p2', isPrimary: false, isVerified: false, number: 'x', source: 'User' }] },
      vi.fn().mockRejectedValue(new ApiError(400, { errors: { 'PhoneNumbers[1].Number': ['Not a phone number.'] } })),
    )
    await user.click(screen.getByRole('button', { name: 'Save' }))
    await screen.findByRole('alert')

    await user.click(screen.getByRole('button', { name: 'Remove phone number 1' }))

    expect(screen.getByLabelText('Phone number 1')).toHaveValue('x')
    expect(screen.getByLabelText('Phone number 1')).toHaveAccessibleDescription('Not a phone number.')

    await user.click(screen.getByRole('button', { name: 'Remove phone number 1' }))
    expect(screen.queryByRole('alert')).not.toBeInTheDocument()
  })

  it('shows an error of a list at the list', async () => {
    const user = userEvent.setup()
    renderForm(withContacts, vi.fn().mockRejectedValue(new ApiError(400, { errors: { EmailAddresses: ['One must be primary.'] } })))

    await user.click(screen.getByRole('button', { name: 'Save' }))

    expect(await screen.findByRole('group', { name: 'Email addresses' })).toHaveAccessibleDescription('One must be primary.')
    expect(screen.getAllByRole('alert')).toHaveLength(1)
  })

  it('offers reload after a 412, and disables Save and Cancel while saving', async () => {
    const user = userEvent.setup()
    const onReload = vi.fn()
    let reject: (error: ApiError) => void = () => {}
    const onSave = vi.fn().mockReturnValue(new Promise<void>((_, r) => (reject = r)))
    render(<ContactDetailsForm name="Edit contact details" person={withContacts} providerDescription="x" onSave={onSave} onCancel={vi.fn()} onReload={onReload} />)

    await user.click(screen.getByRole('button', { name: 'Save' }))
    expect(screen.getByRole('button', { name: 'Save' })).toBeDisabled()
    expect(screen.getByRole('button', { name: 'Cancel' })).toBeDisabled()
    reject(new ApiError(412, {}))

    expect(await screen.findByRole('alert')).toHaveTextContent('Someone else changed this')
    expect(screen.getByRole('button', { name: 'Cancel' })).toBeEnabled()
    await user.click(screen.getByRole('button', { name: 'Reload' }))
    expect(onReload).toHaveBeenCalledOnce()
  })

  it('keeps Save and Cancel disabled after saving, until the page with the form is left', async () => {
    const user = userEvent.setup()
    const { onSave } = renderForm()

    await user.click(screen.getByRole('button', { name: 'Save' }))
    await act(() => Promise.resolve())

    expect(onSave).toHaveBeenCalledOnce()
    expect(screen.getByRole('button', { name: 'Save' })).toBeDisabled()
    expect(screen.getByRole('button', { name: 'Cancel' })).toBeDisabled()
  })

  it('calls onCancel', async () => {
    const user = userEvent.setup()
    const { onCancel } = renderForm()

    await user.click(screen.getByRole('button', { name: 'Cancel' }))

    expect(onCancel).toHaveBeenCalledOnce()
  })

  it('focuses the list when a removal leaves the add button disabled', async () => {
    const user = userEvent.setup()
    const emailAddresses = Array.from({ length: 11 }, (_, i) => ({ address: `a${i + 1}@example.com`, id: `e${i}`, isPrimary: i === 0, isVerified: false, source: 'User' as const }))
    const { onSave } = renderForm({ ...person, emailAddresses })

    await user.click(screen.getByRole('button', { name: 'Remove email address 11' }))

    expect(screen.getByRole('button', { name: 'Add email address' })).toBeDisabled()
    expect(screen.getByRole('group', { name: 'Email addresses' })).toHaveFocus()
    await user.click(screen.getByRole('button', { name: 'Save' }))
    expect(onSave).toHaveBeenCalledWith({ emailAddresses: emailAddresses.slice(0, 10).map((x) => ({ address: x.address, isPrimary: x.isPrimary })), phoneNumbers: [] })
  })

  it('does not show a general message when the rows with errors are removed afterwards', async () => {
    const user = userEvent.setup()
    renderForm(withContacts, vi.fn().mockRejectedValue(new ApiError(400, { errors: { 'PhoneNumbers[0].Number': ['Not a phone number.'] } })))
    await user.click(screen.getByRole('button', { name: 'Save' }))
    await screen.findByRole('alert')

    await user.click(screen.getByRole('button', { name: 'Remove phone number 1' }))

    expect(screen.queryByRole('alert')).not.toBeInTheDocument()
  })

  it.each([
    ['a 412', new ApiError(412, {}), 'Someone else changed this'],
    ['a network error', new ApiError(0, { title: 'The server could not be reached' }), 'The server could not be reached'],
  ])('keeps the form and values, and returns the focus to Save after %s', async (_, failure, message) => {
    const user = userEvent.setup()
    renderForm(withContacts, vi.fn().mockRejectedValue(failure))
    await user.type(screen.getByLabelText('Phone number 1'), '9')

    await user.click(screen.getByRole('button', { name: 'Save' }))

    expect(await screen.findByRole('alert')).toHaveTextContent(message)
    expect(screen.getByLabelText('Phone number 1')).toHaveValue('+4412349')
    expect(screen.getByRole('button', { name: 'Save' })).toBeEnabled()
    expect(screen.getByRole('button', { name: 'Save' })).toHaveFocus()
  })

  it.each([
    ['no primary', [false, false, false], [true, false, false]],
    ['two primaries', [false, true, true], [false, true, false]],
  ])('uses exactly one primary row for %s', async (_, given, expected) => {
    const user = userEvent.setup()
    const { onSave } = renderForm({ ...person, emailAddresses: given.map((isPrimary, i) => ({ address: `a${i}@example.com`, id: `e${i}`, isPrimary, isVerified: false, source: 'User' as const })) })

    await user.click(screen.getByRole('button', { name: 'Save' }))

    expect(onSave).toHaveBeenCalledWith({ emailAddresses: expected.map((isPrimary, i) => ({ address: `a${i}@example.com`, isPrimary })), phoneNumbers: [] })
  })
})
