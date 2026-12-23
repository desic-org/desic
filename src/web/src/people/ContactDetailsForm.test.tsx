import { act, fireEvent, render, screen } from '@testing-library/react'
import userEvent, { type UserEvent } from '@testing-library/user-event'
import { http, HttpResponse } from 'msw'
import { beforeEach, describe, expect, it, vi } from 'vitest'
import { ApiError, type Person } from '../api'
import { choiceLists, person } from '../test/data'
import { server } from '../test/server'
import { ContactDetailsForm } from './ContactDetailsForm'

const withContacts: Person = {
  ...person,
  emailAddresses: [
    { address: 'ada@example.com', id: 'e1', isPrimary: true, isVerified: true, source: 'IdentityProvider' },
    { address: 'ada@home.example', id: 'e2', isPrimary: false, isVerified: false, source: 'User' },
  ],
  phoneNumbers: [{ id: 'p1', isPrimary: true, isVerified: false, number: '+441234', source: 'User' }],
}

beforeEach(() => server.use(...choiceLists)) // the country of a new number is the one of the person's time zone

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
    const remove = screen.getByRole('button', { name: 'Remove email address 2' })
    expect(remove).toHaveAttribute('title', 'Remove email address 2')
    expect(remove).toHaveTextContent(/^$/) // only an icon
    expect(screen.getByLabelText('Country 1')).toHaveValue('United Kingdom (+44)')
    expect(screen.getByLabelText('Phone number 1')).toHaveValue('1234')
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
    const { onSave } = renderForm({ ...withContacts, timeZone: null }) // without a country to start with

    await user.click(screen.getByRole('button', { name: 'Add phone number' }))
    expect(screen.getByLabelText('Country 2')).toHaveFocus() // chosen first
    expect(screen.getByLabelText('Country 2')).toHaveValue('No country')
    await user.type(screen.getByLabelText('Phone number 2'), '+442079460958')
    await user.click(screen.getByRole('button', { name: 'Save' }))

    expect(onSave).toHaveBeenCalledWith(expect.objectContaining({ phoneNumbers: [{ number: '+441234', isPrimary: true }, { number: '+442079460958', isPrimary: false }] }))
  })

  it('requires the rows that can be edited, not those from the identity provider', () => {
    renderForm()

    expect(screen.getByText('* Required')).toBeInTheDocument()
    expect(screen.getByLabelText('Email address 1')).not.toBeRequired()
    expect(screen.getByLabelText('Email address 2')).toBeRequired()
    expect(screen.getByLabelText('Phone number 1')).toBeRequired()
  })

  it.each([
    ['filled in', (user: UserEvent) => user.type(screen.getByLabelText('Phone number 2'), '+442079460958'), [{ number: '+441234', isPrimary: true }, { number: '+442079460958', isPrimary: false }]],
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

  it('removes the error of an email address when it is changed, and not when another one is', async () => {
    const user = userEvent.setup()
    renderForm(withContacts, vi.fn().mockRejectedValue(new ApiError(400, { errors: { 'EmailAddresses[1].Address': ['Not an email address.'] } })))
    await user.click(screen.getByRole('button', { name: 'Save' }))
    await screen.findByRole('alert')
    const second = screen.getByLabelText('Email address 2')

    await user.click(screen.getByRole('button', { name: 'Add email address' }))
    await user.type(screen.getByLabelText('Email address 3'), 'x@example.com')
    expect(second).toHaveAccessibleDescription('Not an email address.')

    await user.type(second, 's')
    expect(screen.queryByRole('alert')).not.toBeInTheDocument()
    expect(second).toBeValid()
  })

  it.each([
    ['a value', (user: UserEvent) => user.type(screen.getByLabelText('Email address 2'), 's')],
    ['the number of rows', (user: UserEvent) => user.click(screen.getByRole('button', { name: 'Remove email address 2' }))],
  ])('removes the error of a list when %s in it is changed, and not for another list', async (_, change) => {
    const user = userEvent.setup()
    renderForm(withContacts, vi.fn().mockRejectedValue(new ApiError(400, { errors: { EmailAddresses: ['Only once.'] } })))
    await user.click(screen.getByRole('button', { name: 'Save' }))
    await screen.findByRole('alert')

    await user.click(screen.getByRole('button', { name: 'Remove phone number 1' }))
    await user.click(screen.getByRole('radio', { name: 'Primary email address 2' }))
    expect(screen.getByRole('alert')).toHaveTextContent('Only once.')

    await change(user)
    expect(screen.queryByRole('alert')).not.toBeInTheDocument()
  })

  it.each([
    ['Email address 2', 'EmailAddresses', ' ', true], // only spaces at the end, which are not sent
    ['Email address 2', 'EmailAddresses', 's', false],
    ['Phone number 1', 'PhoneNumbers', '1', false],
  ])('after typing in %s, keeps the error of its list: %s', async (label, property, keys, isKept) => {
    const user = userEvent.setup()
    renderForm(withContacts, vi.fn().mockRejectedValue(new ApiError(400, { errors: { [property]: ['Only once.'] } })))
    await user.click(screen.getByRole('button', { name: 'Save' }))
    await screen.findByRole('alert')

    await user.type(screen.getByLabelText(label), keys)

    if (isKept) expect(screen.getByRole('alert')).toHaveTextContent('Only once.')
    else expect(screen.queryByText('Only once.')).not.toBeInTheDocument()
  })

  it('keeps an error that comes after the same row was changed while saving, until it is changed again', async () => {
    const user = userEvent.setup()
    let reject: (error: ApiError) => void = () => {}
    renderForm({ ...person, emailAddresses: ['a@example.com', 'b@example.com'].map((address, i) => ({ address, id: address, isPrimary: i === 0, isVerified: false, source: 'User' })) }, vi.fn().mockReturnValue(new Promise<void>((_, r) => (reject = r))))
    const second = screen.getByLabelText('Email address 2')
    await user.click(screen.getByRole('button', { name: 'Save' }))
    await user.type(second, 's')
    reject(new ApiError(400, { errors: { 'EmailAddresses[1].Address': ['Not an email address.'] } }))
    await screen.findByRole('alert')

    await user.type(screen.getByLabelText('Email address 1'), 's')
    expect(second).toHaveAccessibleDescription('Not an email address.')
    await user.type(second, 's')
    expect(screen.queryByRole('alert')).not.toBeInTheDocument()
  })

  it.each([
    ['an email address', 'Email address', 'ADA@home.example ', 'Email address 3 is the same as email address 2'],
    ['a phone number, also when it is written differently', 'Phone number', '+44 1234', 'Phone number 2 is the same as phone number 1'],
  ])('refuses %s that is already in the list, at the row that was added, until one of them is changed', async (_, name, text, error) => {
    const user = userEvent.setup()
    const { onSave } = renderForm({ ...withContacts, phoneNumbers: [{ id: 'p1', isPrimary: true, isVerified: false, number: '+441234', source: 'User' }] })
    await user.click(screen.getByRole('button', { name: `Add ${name.toLowerCase()}` }))
    const added = screen.getAllByLabelText(new RegExp(`^${name} \\d$`)).at(-1)!
    const other = screen.getAllByLabelText(new RegExp(`^${name} \\d$`)).at(-2)!
    if (name === 'Phone number') {
      await user.clear(other)
      await user.type(other, '+442079460958')
    }
    await user.type(added, name === 'Phone number' ? '020 7946 0958' : text)
    expect(screen.queryByRole('alert')).not.toBeInTheDocument()

    await user.click(screen.getByRole('button', { name: 'Save' }))
    expect(added).toHaveAccessibleDescription(error)
    expect(onSave).not.toHaveBeenCalled()

    await user.type(other, '{Backspace}')
    expect(added).toBeValid()
  })

  it('checks an email address after leaving it', async () => {
    const user = userEvent.setup()
    renderForm()
    await user.click(screen.getByRole('button', { name: 'Add email address' }))
    await user.keyboard('ada')
    expect(screen.queryByRole('alert')).not.toBeInTheDocument()

    await user.tab()

    expect(await screen.findByRole('alert')).toHaveTextContent('Email address 3 must be one address without spaces, like name@example.com')
  })

  it('gives the error of the same value twice only to the row that was changed', async () => {
    const user = userEvent.setup()
    renderForm({ ...person, emailAddresses: ['a@example.com', 'b@example.com'].map((address, i) => ({ address, id: address, isPrimary: i === 0, isVerified: false, source: 'User' })) })
    await user.click(screen.getByRole('button', { name: 'Add email address' }))
    await user.click(screen.getByRole('button', { name: 'Add email address' }))
    await user.type(screen.getByLabelText('Email address 3'), 'x@example.com')
    await user.type(screen.getByLabelText('Email address 4'), 'X@example.com')
    await user.clear(screen.getByLabelText('Email address 1'))
    await user.type(screen.getByLabelText('Email address 1'), 'b@example.com') // the same as one that wasn't changed, below it

    await user.click(screen.getByRole('button', { name: 'Save' }))

    expect(screen.getAllByRole('alert').map((x) => x.textContent)).toEqual(['Email address 1 is the same as email address 2', 'Email address 4 is the same as email address 3'])
    expect(screen.getByLabelText('Email address 1')).toHaveFocus()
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
    await user.clear(screen.getByLabelText('Phone number 1'))
    await user.type(screen.getByLabelText('Phone number 1'), '02079460958')

    await user.click(screen.getByRole('button', { name: 'Save' }))

    expect(await screen.findByRole('alert')).toHaveTextContent(message)
    expect(screen.getByLabelText('Phone number 1')).toHaveValue('020 7946 0958')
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

  describe('the phone numbers', () => {
    const phone = (number: string, source: 'IdentityProvider' | 'User' = 'User') => ({ id: number, isPrimary: false, isVerified: false, number, source })
    const withPhones = (...phoneNumbers: ReturnType<typeof phone>[]): Person => ({ ...person, phoneNumbers: phoneNumbers.map((x, i) => ({ ...x, isPrimary: i === 0 })) })

    it('formats a number while typing, and shows it as in its country after leaving the field', async () => {
      const user = userEvent.setup()
      const { onSave } = renderForm(person)
      await user.click(screen.getByRole('button', { name: 'Add phone number' }))

      await user.type(screen.getByLabelText('Phone number 1'), '+33612345678')
      expect(screen.getByLabelText('Phone number 1')).toHaveValue('+33 6 12 34 56 78')
      expect(screen.getByLabelText('Country 1')).toHaveValue('France (+33)')
      await user.tab()
      expect(screen.getByLabelText('Phone number 1')).toHaveValue('06 12 34 56 78')
      await user.click(screen.getByRole('button', { name: 'Save' }))

      expect(onSave).toHaveBeenCalledWith({ emailAddresses: [], phoneNumbers: [{ number: '+33612345678', isPrimary: true }] })
    })

    it('does not format while changing the middle or deleting, which would move the cursor', async () => {
      const user = userEvent.setup()
      renderForm(withPhones(phone('+442079460958')))
      const field = screen.getByLabelText('Phone number 1')

      await user.type(field, '1', { initialSelectionStart: 5, initialSelectionEnd: 5 })
      expect(field).toHaveValue('020 71946 0958')
      await user.clear(field)
      await user.type(field, '02079460958{Backspace}{Backspace}{Backspace}{Backspace}')
      expect(field).toHaveValue('020 7946 ')
    })

    it.each([
      ['+442079460958', 'nether', '+312079460958'],
      ['+33612345678', 'spain', '+34612345678'], // shown with a 0, which Spain doesn't have
    ])('changes the country of %s', async (saved, country, number) => {
      const user = userEvent.setup()
      const { onSave } = renderForm(withPhones(phone(saved)))

      await user.click(screen.getByLabelText('Country 1'))
      await user.keyboard(`${country}{Enter}`)
      await user.click(screen.getByRole('button', { name: 'Save' }))

      expect(onSave).toHaveBeenCalledWith({ emailAddresses: [], phoneNumbers: [{ number, isPrimary: true }] })
    })

    it('sends numbers that are not changed as they were saved, also when the package would refuse or change them, and after using their fields', async () => {
      const user = userEvent.setup()
      const numbers = ['+441234', '+4402079460958', '+999123456', '+80012345678']
      const { onSave } = renderForm(withPhones(...numbers.map((x) => phone(x)), phone('+33061234567', 'IdentityProvider')))

      for (let i = 1; i <= numbers.length; i++) {
        await user.click(screen.getByLabelText(`Phone number ${i}`))
        await user.tab()
      }
      await user.click(screen.getByRole('button', { name: 'Save' }))

      expect(onSave).toHaveBeenCalledWith({ emailAddresses: [], phoneNumbers: [...numbers, '+33061234567'].map((number, i) => ({ number, isPrimary: i === 0 })) })
    })

    it('sends a number as it was saved after choosing the same country again', async () => {
      const user = userEvent.setup()
      const { onSave } = renderForm(withPhones(phone('+4402079460958')))

      await user.click(screen.getByLabelText('Country 1'))
      await user.keyboard('{Enter}')
      await user.click(screen.getByRole('button', { name: 'Save' }))

      expect(onSave).toHaveBeenCalledWith({ emailAddresses: [], phoneNumbers: [{ number: '+4402079460958', isPrimary: true }] })
    })

    // typed in the first country, whose notation adds or removes a 0, a 06 or a 1 when the field is left
    it.each([
      ['612345678', 'France', 'Spain', '+34612345678'],
      ['3123456789', 'United Kingdom', 'Italy', '+393123456789'],
      ['612345678', 'Hungary', 'Netherlands', '+31612345678'],
      ['15123456789', 'United States', 'Germany', '+4915123456789'],
    ])('uses the digits that were typed (%s in %s) after choosing %s', async (digits, first, second, number) => {
      const user = userEvent.setup()
      const { onSave } = renderForm(person)
      const choose = async (country: string) => {
        await user.click(screen.getByLabelText('Country 1'))
        await user.keyboard(`${country}{Enter}`)
      }
      await user.click(screen.getByRole('button', { name: 'Add phone number' }))
      await choose(first)
      await user.type(screen.getByLabelText('Phone number 1'), digits)

      await choose(second)
      await user.click(screen.getByRole('button', { name: 'Save' }))

      expect(onSave).toHaveBeenCalledWith({ emailAddresses: [], phoneNumbers: [{ number, isPrimary: true }] })
    })

    it.each([
      ['+393123456789', 'United Kingdom', 'Italy'],
      ['+34612345678', 'France', 'Spain'],
      ['+33061234567', 'United States', 'France'], // impossible
      ['+80012345678', 'Netherlands', 'No country'],
      ['+4402079460958', 'United Kingdom', 'No country'],
    ])('sends %s as it was saved after choosing %s and then %s again', async (number, other, country) => {
      const user = userEvent.setup()
      const { onSave } = renderForm(withPhones(phone(number)))

      for (const x of [other, country]) {
        await user.click(screen.getByLabelText('Country 1'))
        await user.click(screen.getByRole('option', { name: new RegExp(`^${x}( \\(|$)`) }))
      }
      await user.click(screen.getByRole('button', { name: 'Save' }))

      expect(onSave).toHaveBeenCalledWith({ emailAddresses: [], phoneNumbers: [{ number, isPrimary: true }] })
    })

    it('shows the complete number of the chosen country after choosing no country', async () => {
      const user = userEvent.setup()
      renderForm(withPhones(phone('+442079460958')))

      for (const x of ['Netherlands (+31)', 'No country']) {
        await user.click(screen.getByLabelText('Country 1'))
        await user.click(screen.getByRole('option', { name: x }))
      }

      expect(screen.getByLabelText('Phone number 1')).toHaveValue('+31 2079460958')
    })

    it.each([
      ['+33061234567', '5{Backspace}'],
      ['+12', '3{Backspace}'], // shown without a country, but +1 has one
      ['+4402079460958', ' '], // the package would leave out the 0
    ])('sends the impossible number %s as it was saved after typing "%s"', async (number, keys) => {
      const user = userEvent.setup()
      const { onSave } = renderForm(withPhones(phone(number)))
      const country = screen.getByLabelText<HTMLInputElement>('Country 1').value

      await user.type(screen.getByLabelText('Phone number 1'), keys)
      await user.click(screen.getByRole('button', { name: 'Save' }))

      expect(onSave).toHaveBeenCalledWith({ emailAddresses: [], phoneNumbers: [{ number, isPrimary: true }] })
      expect(screen.getByLabelText('Country 1')).toHaveValue(country)
    })

    it.each([
      ["with the country of the person's time zone", 'Europe/London', 'United Kingdom (+44)', 'Phone number 1'],
      ['without a country when there is no time zone, and then continues there', null, 'No country', 'Country 1'],
    ])('adds a row %s', async (_, timeZone, country, focused) => {
      const user = userEvent.setup()
      renderForm({ ...person, timeZone })
      await vi.waitFor(async () => {
        await user.click(screen.getByRole('button', { name: 'Add phone number' }))
        const added = screen.getAllByLabelText(/^Country/).at(-1)
        expect(added).toHaveValue(country) // the list of time zones is loaded first
      })

      const number = screen.getAllByLabelText(/^Country/).length
      expect(screen.getByLabelText(focused.replace('1', String(number)))).toHaveFocus()
    })

    it('adds and sends a number without a country when the time zones can not be loaded', async () => {
      const user = userEvent.setup()
      server.use(http.get('/api/v1/iana-time-zones', () => HttpResponse.json({}, { status: 500 })))
      const { onSave } = renderForm(person)

      await user.click(screen.getByRole('button', { name: 'Add phone number' }))
      expect(screen.getByLabelText('Country 1')).toHaveValue('No country')
      await user.type(screen.getByLabelText('Phone number 1'), '+442079460958')
      await user.click(screen.getByRole('button', { name: 'Save' }))

      expect(onSave).toHaveBeenCalledWith({ emailAddresses: [], phoneNumbers: [{ number: '+442079460958', isPrimary: true }] })
      expect(screen.queryByRole('alert')).not.toBeInTheDocument()
    })

    it('keeps the error of an email address that is not changed when a number is refused before sending', async () => {
      const user = userEvent.setup()
      renderForm(withContacts, vi.fn().mockRejectedValue(new ApiError(400, { errors: { 'EmailAddresses[1].Address': ['Not an email address.'] } })))
      await user.click(screen.getByRole('button', { name: 'Save' }))
      await screen.findByRole('alert')

      await user.type(screen.getByLabelText('Phone number 1'), '5')
      await user.click(screen.getByRole('button', { name: 'Save' }))

      expect(screen.getByLabelText('Phone number 1')).toHaveAccessibleDescription('Phone number 1 is too short for United Kingdom')
      expect(screen.getByLabelText('Email address 2')).toHaveAccessibleDescription('Not an email address.')
      expect(screen.getByLabelText('Email address 2')).toHaveFocus() // the first one
    })

    it('removes the earlier error of the whole form when a number is refused before sending', async () => {
      const user = userEvent.setup()
      renderForm(withContacts, vi.fn().mockRejectedValue(new ApiError(500, { title: 'Something is wrong.' })))
      await user.click(screen.getByRole('button', { name: 'Save' }))
      expect(await screen.findByRole('alert')).toHaveTextContent('Something is wrong.')

      await user.type(screen.getByLabelText('Phone number 1'), '5')
      await user.click(screen.getByRole('button', { name: 'Save' }))

      expect(screen.getByRole('alert')).toHaveTextContent('Phone number 1 is too short for United Kingdom')
      expect(screen.getByLabelText('Phone number 1')).toHaveFocus()
    })

    it('refuses a changed number that is impossible, at its row, and sends nothing until it is right', async () => {
      const user = userEvent.setup()
      const { onSave } = renderForm(withPhones(phone('+441234'), phone('+442079460958')))
      const second = screen.getByLabelText('Phone number 2')
      await user.clear(second)
      await user.type(second, '0207946')

      await user.click(screen.getByRole('button', { name: 'Save' }))

      expect(onSave).not.toHaveBeenCalled()
      expect(screen.getByRole('alert')).toHaveTextContent('Phone number 2 is too short for United Kingdom')
      expect(second).toHaveAccessibleDescription('Phone number 2 is too short for United Kingdom')
      expect(second).toHaveFocus()
      expect(second).toHaveValue('020 7946')
      expect(screen.getByLabelText('Country 2')).toBeValid()

      await user.type(second, '0958')
      await user.click(screen.getByRole('button', { name: 'Save' }))
      expect(screen.queryByRole('alert')).not.toBeInTheDocument()
      expect(onSave).toHaveBeenCalledOnce()
    })

    it('checks a refused number again until it is right, and starts over then', async () => {
      const user = userEvent.setup()
      renderForm(withPhones(phone('+12025550123'), phone('+442079460959')))
      const first = screen.getByLabelText('Phone number 1')
      await user.clear(first)
      await user.type(first, '202555')
      await user.click(screen.getByRole('button', { name: 'Save' }))
      expect(first).toHaveAccessibleDescription('Phone number 1 is too short for United States')

      await user.type(first, '012')
      expect(first).toHaveAccessibleDescription('Phone number 1 is too short for United States')
      await user.clear(first)
      await user.paste('202555012345')
      expect(first).toHaveAccessibleDescription('Phone number 1 is too long for United States')
      await user.type(first, '{Backspace}{Backspace}')
      expect(first).toBeValid()
      expect(screen.queryByRole('alert')).not.toBeInTheDocument()

      await user.type(first, '{Backspace}')
      expect(screen.queryByRole('alert')).not.toBeInTheDocument()
      await user.click(screen.getByRole('button', { name: 'Save' }))
      expect(first).toHaveAccessibleDescription('Phone number 1 is too short for United States')
    })

    it('checks a number after leaving it, but not when going to its country', async () => {
      const user = userEvent.setup()
      renderForm({ ...person, timeZone: null })
      await user.click(screen.getByRole('button', { name: 'Add phone number' }))
      await user.type(screen.getByLabelText('Phone number 1'), '612345678')

      await user.click(screen.getByLabelText('Country 1'))
      await act(() => new Promise((resolve) => setTimeout(resolve, 5)))
      expect(screen.queryByRole('alert')).not.toBeInTheDocument()

      await user.click(screen.getByRole('button', { name: 'Add email address' }))
      expect(await screen.findByRole('alert')).toHaveTextContent('Choose a country for phone number 1, or start it with + and the country code')
      expect(screen.getByLabelText('Email address 1')).toHaveFocus()
    })

    it('removes the error when choosing a country makes the number right', async () => {
      const user = userEvent.setup()
      renderForm({ ...person, timeZone: null })
      await user.click(screen.getByRole('button', { name: 'Add phone number' }))
      await user.type(screen.getByLabelText('Phone number 1'), '0612345678')
      await user.click(screen.getByRole('button', { name: 'Save' }))
      expect(screen.getByRole('alert')).toHaveTextContent('Choose a country')

      await user.click(screen.getByLabelText('Country 1'))
      await user.keyboard('nether{Enter}')

      expect(screen.getByLabelText('Phone number 1')).toHaveValue('06 12345678')
      expect(screen.queryByRole('alert')).not.toBeInTheDocument()
    })

    it('keeps an error of the api when leaving the field only writes the number differently, until it is changed', async () => {
      const user = userEvent.setup()
      renderForm(withPhones(phone('+12025550123')), vi.fn().mockRejectedValue(new ApiError(400, { errors: { 'PhoneNumbers[0].Number': ['Not accepted.'] } })))
      const field = screen.getByLabelText('Phone number 1')
      await user.clear(field)
      await user.type(field, '12025550124{Enter}')
      expect(await screen.findByRole('alert')).toHaveTextContent('Not accepted.')

      await user.tab()
      expect(field).toHaveValue('(202) 555-0124')
      expect(field).toHaveAccessibleDescription('Not accepted.')

      await user.type(field, '{Backspace}')
      expect(screen.queryByRole('alert')).not.toBeInTheDocument()
      await user.type(field, '4') // also when it is the same number again
      expect(screen.queryByRole('alert')).not.toBeInTheDocument()
    })

    it('keeps the error of the list when it comes while a number is being changed', async () => {
      const user = userEvent.setup()
      let reject: (error: ApiError) => void = () => {}
      renderForm(withPhones(phone('+442079460958'), phone('+12025550123')), vi.fn().mockReturnValue(new Promise<void>((_, r) => (reject = r))))
      await user.click(screen.getByRole('button', { name: 'Save' }))
      const second = screen.getByLabelText('Phone number 2')
      await user.clear(second)
      await user.type(second, '12025550124')

      reject(new ApiError(400, { errors: { PhoneNumbers: ['Only once.'] } })) // the focus then goes from the number to the list

      expect(await screen.findByRole('alert')).toHaveTextContent('Only once.')
      await vi.waitFor(() => expect(second).toHaveValue('(202) 555-0124'))
      expect(screen.getByRole('alert')).toHaveTextContent('Only once.')
    })

    it('removes spaces at the start and the end of a number when leaving it, also of one that is refused', async () => {
      const user = userEvent.setup()
      renderForm(withPhones(phone('+442079460958')))
      const field = screen.getByLabelText('Phone number 1')
      await user.clear(field)

      await user.type(field, ' 020 7946 ext ')
      await user.tab()

      expect(field).toHaveValue('020 7946ext') // formatted while typing
      expect(screen.getByRole('alert')).toHaveTextContent('Phone number 1 can only have digits, without an extension or other text')
    })

    it('removes a space at the start of a saved number when leaving it, without writing it differently', async () => {
      const user = userEvent.setup()
      const { onSave } = renderForm(withPhones(phone('+442079460958')))
      const field = screen.getByLabelText('Phone number 1')
      const written = (field as HTMLInputElement).value

      await user.type(field, ' ', { initialSelectionStart: 0, initialSelectionEnd: 0 })
      expect(field).toHaveValue(` ${written}`)
      await user.tab()

      expect(field).toHaveValue(written)
      await user.click(screen.getByRole('button', { name: 'Save' }))
      expect(onSave).toHaveBeenCalledExactlyOnceWith(expect.objectContaining({ phoneNumbers: [{ number: '+442079460958', isPrimary: true }] }))
    })

    it('refuses the same number twice, also when the other one was saved and only its country was changed', async () => {
      const user = userEvent.setup()
      const { onSave } = renderForm(withPhones(phone('+12025550123'), phone('+442079460958')))
      await user.click(screen.getByLabelText('Country 2'))
      await user.click(screen.getByRole('option', { name: 'No country' }))
      const first = screen.getByLabelText('Phone number 1')
      await user.clear(first)

      await user.type(first, '+442079460958')
      await user.tab()

      expect(screen.getByRole('alert')).toHaveTextContent('Phone number 1 is the same as phone number 2')
      await user.click(screen.getByRole('button', { name: 'Save' }))
      expect(onSave).not.toHaveBeenCalled()
    })

    it('does not change a number when going to another window', async () => {
      const user = userEvent.setup()
      renderForm(withPhones(phone('+442079460958')))
      const field = screen.getByLabelText('Phone number 1')
      await user.clear(field)
      await user.type(field, '12 x ')

      fireEvent.blur(field) // the focus stays where it is in the page

      expect(field).toHaveValue('12x ') // formatted while typing, but not trimmed
    })

    it('sends a number with a space at the start that was typed in the middle', async () => {
      const user = userEvent.setup()
      const { onSave } = renderForm(withPhones(phone('+442079460958')))
      const field = screen.getByLabelText('Phone number 1')
      await user.clear(field)
      await user.type(field, '020 7946 0959')

      await user.type(field, ' ', { initialSelectionStart: 0, initialSelectionEnd: 0 })
      expect(field).toHaveValue(' 020 7946 0959')
      await user.keyboard('{Enter}')

      expect(onSave).toHaveBeenCalledExactlyOnceWith(expect.objectContaining({ phoneNumbers: [{ number: '+442079460959', isPrimary: true }] }))
    })

    it('shows a number from the identity provider complete and read-only, without a country', () => {
      renderForm(withPhones(phone('+31612345678', 'IdentityProvider')))

      const field = screen.getByLabelText('Phone number 1')
      expect(field).toHaveValue('+31 6 12345678')
      expect(field).toHaveAttribute('readonly')
      expect(field).toHaveAccessibleDescription('From your identity provider')
      expect(screen.queryByLabelText('Country 1')).not.toBeInTheDocument()
    })
  })
})
