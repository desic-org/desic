import { fireEvent, render, screen } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import { useState } from 'react'
import { describe, expect, it, vi } from 'vitest'
import { ChoiceField } from './ChoiceField'

const choices = [{ value: 'a', text: 'Amsterdam', detail: 'Netherlands' }, { value: 'b', text: 'Berlin' }, { value: 'c', text: 'Cairo' }]
const submit = vi.fn((event: React.SubmitEvent) => event.preventDefault())

function Example({ status, error }: { status?: string; error?: string }) {
  const [value, setValue] = useState('b')
  return <form onSubmit={submit}><ChoiceField choices={choices} emptyText="Not set" error={error} label="City" status={status} value={value} onChange={setValue} /><output>{value}</output><button>Save</button></form>
}
const field = () => screen.getByRole('combobox', { name: 'City' })
const active = () => document.getElementById(field().getAttribute('aria-activedescendant') ?? '')?.textContent

describe('ChoiceField', () => {
  it.each([
    ['typing and Enter', 'nether{Enter}', 'a'],
    ['typing after moving', '{ArrowUp}{ArrowUp}cairo{Enter}', 'c'],
    ['the next one', '{ArrowDown}{ArrowDown}{Enter}', 'c'],
    ['the previous one', '{ArrowUp}{ArrowUp}{Enter}', 'a'],
    ['no value', '{ArrowDown}{PageUp}{Enter}', ''],
    ['the last one', '{ArrowDown}{PageDown}{Enter}', 'c'],
    ['emptying it', '{Backspace}{Enter}', ''],
    ['leaving without choosing', 'cairo{Tab}', 'b'],
    ['Escape', 'cairo{Escape}', 'b'],
    ['nothing found', 'atlantis{Enter}{Tab}', 'b'],
  ])('with the keyboard: %s', async (_, keys, expected) => {
    submit.mockClear()
    const user = userEvent.setup()
    render(<Example />)
    await user.tab()
    await user.keyboard(keys)
    expect(screen.getByRole('status')).toHaveTextContent(new RegExp(`^${expected}$`))
    expect(field()).toHaveValue(['Not set', 'Amsterdam', 'Berlin', 'Cairo'][' abc'.indexOf(expected || ' ')])
    expect(field()).toHaveAttribute('aria-expanded', 'false')
    expect(submit).not.toHaveBeenCalled() // Enter only chooses
  })

  it('chooses with a click, and keeps the focus', async () => {
    const user = userEvent.setup()
    render(<Example />)
    await user.click(field())
    expect(screen.getByRole('option', { name: 'Berlin' })).toHaveAttribute('aria-selected', 'true')
    expect(active()).toBe('Berlin')
    await user.click(screen.getByRole('option', { name: /Amsterdam/ }))
    expect(field()).toHaveValue('Amsterdam')
    expect(field()).toHaveFocus()
    expect(screen.queryByRole('listbox')).not.toBeInTheDocument()
  })

  it.each([
    ['what was typed', 'cairo', 'Cairo', 'c'],
    ['the saved value', '{ArrowDown}', 'Berlin', 'b'],
    ['the saved value, also after moving', '{ArrowDown}{ArrowDown}', 'Berlin', 'b'],
  ])('makes the entry for %s active when the list is loaded while it is open', async (_, keys, expectedActive, expected) => {
    const scrollIntoView = vi.fn<(this: Element) => void>()
    Element.prototype.scrollIntoView = scrollIntoView // jsdom doesn't have it
    const user = userEvent.setup()
    const { rerender } = render(<Example status="Loading..." />)
    await user.tab()
    await user.keyboard(keys)
    expect(scrollIntoView).not.toHaveBeenCalled()

    rerender(<Example />)
    expect(active()).toBe(expectedActive)
    expect(scrollIntoView.mock.contexts).toEqual([screen.getByRole('option', { name: expectedActive })])
    await user.keyboard('{Enter}')
    expect(screen.getByRole('status')).toHaveTextContent(expected)
  })

  it('replaces the text when something is typed after a click, also when the field already had the focus', async () => {
    const user = userEvent.setup()
    render(<Example />)
    await user.click(field())
    await user.click(screen.getByRole('option', { name: /Amsterdam/ }))
    await user.click(field())
    await user.keyboard('cairo')
    expect(field()).toHaveValue('cairo')
  })

  it('shows the first entry again when more is typed', async () => {
    const scrollIntoView = vi.fn<(this: Element) => void>()
    Element.prototype.scrollIntoView = scrollIntoView
    const user = userEvent.setup()
    render(<Example />)
    await user.tab()
    await user.keyboard('c')
    scrollIntoView.mockClear()
    await user.keyboard('a')
    expect(scrollIntoView.mock.contexts).toEqual([screen.getByRole('option', { name: 'Cairo' })])
  })

  it('ignores the Enter that ends the input of an input method', async () => {
    const user = userEvent.setup()
    render(<Example />)
    await user.tab()
    await user.keyboard('cairo')
    fireEvent.keyDown(field(), { key: 'Enter', isComposing: true })
    expect(field()).toHaveAttribute('aria-expanded', 'true')
    expect(screen.getByRole('status')).toHaveTextContent('b')
  })

  it('says why there is nothing to choose, and keeps the value', async () => {
    const user = userEvent.setup()
    render(<Example status="Loading..." error="Unknown." />)
    expect(field()).toHaveValue('Berlin')
    expect(field()).toBeInvalid()
    expect(field()).toHaveAccessibleDescription('Unknown.')
    await user.click(field())
    expect(screen.getByRole('option')).toHaveTextContent('Loading...')
    expect(active()).toBe('Loading...') // read by screen readers
    await user.keyboard('{Enter}{Tab}')
    expect(screen.getByRole('status')).toHaveTextContent('b')
  })
})
