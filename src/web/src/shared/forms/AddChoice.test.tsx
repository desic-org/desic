import { fireEvent, screen, within } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import { useState, type ComponentProps } from 'react'
import { describe, expect, it, vi } from 'vitest'
import { ApiError } from '../../api'
import { renderPage } from '../../test/renderPage'
import { AddChoice } from './AddChoice'

const choices = [{ detail: 'See people', text: 'people.read', value: 'people.read' }, { text: 'users.read', value: 'users.read' }]
const field = () => screen.getByRole('combobox', { name: 'Permission' })
const addButton = () => screen.getByRole('button', { name: 'Add' })

function Page(props: Pick<ComponentProps<typeof AddChoice>, 'onAdd' | 'onClose' | 'status'> & { given?: string[] }) {
  const [saving, setSaving] = useState(false)
  return (
    <>
      <AddChoice choices={choices} given={[]} label="Permission" saving={saving} setSaving={setSaving} {...props} />
      <button>Something else</button>
    </>
  )
}

function renderForm(onAdd: (value: string) => Promise<void>, onClose = () => {}, status?: string, given?: string[]) {
  renderPage(<Page given={given} status={status} onAdd={onAdd} onClose={onClose} />)
}

async function choose(user: ReturnType<typeof userEvent.setup>, name: RegExp) {
  await user.click(field())
  await user.click(screen.getByRole('option', { name }))
}

describe('AddChoice', () => {
  it('adds nothing by choosing alone, and stays open after adding, to add another one', async () => {
    const user = userEvent.setup()
    let answer = () => {}
    const onAdd = vi.fn(() => new Promise<void>((resolve) => (answer = resolve)))
    renderForm(onAdd)
    expect(field()).toHaveFocus()

    await choose(user, /^people.read/)
    expect(onAdd).not.toHaveBeenCalled()
    await user.dblClick(addButton())
    expect(onAdd.mock.calls).toEqual([['people.read']])
    expect(addButton()).toBeDisabled()
    expect(screen.getByRole('button', { name: 'Close' })).toBeDisabled()
    answer()

    await vi.waitFor(() => expect(field()).toHaveFocus())
    expect(screen.getByRole('status')).toHaveTextContent('people.read added')
    expect(field()).toHaveValue('Choose...')
    expect(addButton()).toBeEnabled()
  })

  it('adds one after the other with only the keyboard', async () => {
    const user = userEvent.setup()
    const onAdd = vi.fn(() => Promise.resolve())
    renderForm(onAdd)

    await user.keyboard('people{Enter}{Enter}')
    await vi.waitFor(() => expect(field()).toHaveValue('Choose...'))
    await user.keyboard('users{Enter}{Enter}')

    expect(onAdd.mock.calls).toEqual([['people.read'], ['users.read']])
  })

  it('adds nothing with a double click on an entry, whose second click is on what was under the list', async () => {
    const user = userEvent.setup()
    const onAdd = vi.fn()
    renderForm(onAdd)
    await choose(user, /^people.read/)

    expect(fireEvent.mouseDown(addButton(), { detail: 2 })).toBe(false) // prevented, so it doesn't take the focus
    fireEvent.click(addButton(), { detail: 2 })
    expect(onAdd).not.toHaveBeenCalled()
    expect(field()).toHaveValue('people.read')

    await user.click(addButton())
    expect(onAdd.mock.calls).toEqual([['people.read']])
  })

  it('leaves the focus alone when the user has moved on to something else before it is added', async () => {
    const user = userEvent.setup()
    let answer = () => {}
    renderForm(() => new Promise<void>((resolve) => (answer = resolve)))

    await choose(user, /^people.read/)
    await user.click(addButton())
    await user.click(screen.getByRole('button', { name: 'Something else' }))
    answer()

    await vi.waitFor(() => expect(addButton()).toBeEnabled())
    expect(screen.getByRole('button', { name: 'Something else' })).toHaveFocus()
  })

  it('asks to choose something until that is done', async () => {
    const user = userEvent.setup()
    const onAdd = vi.fn()
    renderForm(onAdd)

    for (let i = 0; i < 2; i++) {
      await user.click(addButton())
      expect(field()).toHaveAccessibleDescription('Choose a permission')
      expect(field()).toHaveFocus()
      await choose(user, /^users.read/)
      expect(screen.queryByRole('alert')).not.toBeInTheDocument()
      await choose(user, /^Choose/)
    }
    expect(onAdd).not.toHaveBeenCalled()
  })

  it('does not add what was chosen earlier when something else was typed without choosing it', async () => {
    const user = userEvent.setup()
    const onAdd = vi.fn()
    renderForm(onAdd)

    await choose(user, /^people.read/)
    await user.keyboard('users')
    await user.click(addButton())

    expect(onAdd).not.toHaveBeenCalled()
    expect(field()).toHaveAccessibleDescription('Choose a permission')
    await user.keyboard('{ArrowDown}{Enter}')
    await user.click(addButton())
    expect(onAdd.mock.calls).toEqual([['users.read']])
  })

  it('shows what is already given, and never adds the next one in its place', async () => {
    const user = userEvent.setup()
    const onAdd = vi.fn()
    renderForm(onAdd, undefined, undefined, ['people.read'])

    await user.keyboard('read')
    expect(screen.getAllByRole('option').map((x) => x.textContent)).toEqual(['people.readSee peopleAlready given', 'users.read'])
    await user.keyboard('{Enter}')
    await user.click(addButton())

    expect(onAdd).not.toHaveBeenCalled()
    expect(field()).toHaveAccessibleDescription('Choose a permission')
  })

  it('shows an error of the api and keeps what was chosen, until the next time', async () => {
    const user = userEvent.setup()
    const onAdd = vi.fn().mockRejectedValueOnce(new ApiError(403, { detail: "You can't give this" })).mockResolvedValue(undefined)
    renderForm(onAdd)

    await choose(user, /^users.read/)
    await user.click(addButton())
    expect(await screen.findByRole('alert')).toHaveTextContent("You can't give this")
    expect(field()).toHaveFocus()
    expect(field()).toHaveValue('users.read')
    await user.click(addButton())

    await vi.waitFor(() => expect(screen.getByRole('status')).toHaveTextContent('users.read added'))
    expect(screen.queryByRole('alert')).not.toBeInTheDocument()
  })

  it('closes without adding what was chosen', async () => {
    const user = userEvent.setup()
    const onAdd = vi.fn()
    const onClose = vi.fn()
    renderForm(onAdd, onClose)

    await choose(user, /^users.read/)
    await user.click(screen.getByRole('button', { name: 'Close' }))

    expect(onClose).toHaveBeenCalledOnce()
    expect(onAdd).not.toHaveBeenCalled()
  })

  it('shows the status in place of the choices', async () => {
    const user = userEvent.setup()
    renderForm(vi.fn(), undefined, 'Loading...')

    await user.click(field())

    expect(within(screen.getByRole('listbox')).getAllByRole('option').map((x) => x.textContent)).toEqual(['Loading...'])
  })
})
