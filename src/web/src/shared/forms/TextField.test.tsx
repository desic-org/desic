import { act, fireEvent, render, screen } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import { useRef, useState, type ComponentProps } from 'react'
import { describe, expect, it, vi } from 'vitest'
import { TextField } from './TextField'

const rules = { maxLength: 8, minLength: 3, pattern: '^[a-z]+(-[a-z]+)*$' }

// a form with two fields, of which only the first is tested
function Form({ onSubmit, start = '', withGroup, ...props }: Partial<ComponentProps<typeof TextField>> & { onSubmit?: (text: string) => void; start?: string; withGroup?: boolean }) {
  const [text, setText] = useState(start)
  const group = useRef<HTMLDivElement>(null)
  return (
    <form onSubmit={(event) => { event.preventDefault(); onSubmit?.(text) }}>
      <div ref={group}>
        <TextField label="Code" rules={rules} patternText="can only have letters" {...props} group={withGroup ? group : undefined} value={text} onChange={setText} />
        <input aria-label="Other" />
      </div>
      <button>Save</button>
    </form>
  )
}

const code = () => screen.getByLabelText('Code')
const settle = () => act(() => new Promise((resolve) => setTimeout(resolve, 5))) // an error on leaving waits for the click
const expectError = (text: string) => {
  expect(screen.getByRole('alert')).toHaveTextContent(text)
  expect(code()).toHaveAccessibleDescription(text)
  expect(code()).toHaveAttribute('aria-invalid', 'true')
}
const expectNoError = () => {
  expect(screen.queryByRole('alert')).not.toBeInTheDocument()
  expect(code()).toHaveAttribute('aria-invalid', 'false')
}

describe('TextField', () => {
  it('only shows what typing more can not solve while typing, until it is solved', async () => {
    const user = userEvent.setup()
    render(<Form />)

    await user.type(code(), 'a-')
    expectNoError()
    await user.keyboard('-')
    expectError('Code can only have letters')
    expect(code()).toHaveFocus()
    await user.keyboard('{Backspace}bcdefg')
    expectNoError()
    await user.keyboard('h')
    expectError('Code can have at most 8 characters')
  })

  it('shows another problem that typing can not solve straight away', async () => {
    const user = userEvent.setup()
    render(<Form />)
    await user.type(code(), 'abcdefg h')
    expectError('Code can only have letters')

    fireEvent.change(code(), { target: { value: 'abcdefgxh' } }) // the space replaced

    expectError('Code can have at most 8 characters')
  })

  it('keeps an error of the api until what is sent changes, not for a space at the end', async () => {
    const user = userEvent.setup()
    render(<Form start="abc" error="Code is taken" />)
    expectError('Code is taken')

    await user.type(code(), ' ')
    expectError('Code is taken')
    fireEvent.change(code(), { target: { value: 'abcd' } })
    expectNoError()
  })

  it('shows every problem after leaving it, and starts over when it is solved', async () => {
    const user = userEvent.setup()
    render(<Form />)

    await user.type(code(), 'ab')
    await user.tab()
    await settle()
    expectError('Code must have at least 3 characters')
    expect(screen.getByLabelText('Other')).toHaveFocus()

    await user.type(code(), 'c')
    expectNoError()
    await user.keyboard('{Backspace}')
    expectNoError() // not before it is left again
    await user.tab()
    await settle()
    expectError('Code must have at least 3 characters')
  })

  it('waits for the end of the click that leaves it, so that the click does not miss', async () => {
    const user = userEvent.setup()
    render(<Form />)
    await user.type(code(), 'ab')

    await user.pointer({ keys: '[MouseLeft>]', target: screen.getByLabelText('Other') })
    await settle()
    expect(code()).not.toHaveFocus()
    expectNoError()

    await user.pointer('[/MouseLeft]')
    await settle()
    expectError('Code must have at least 3 characters')
  })

  it('is not left by going to another window', async () => {
    const user = userEvent.setup()
    render(<Form />)
    await user.type(code(), 'ab ')

    fireEvent.blur(code()) // the focus stays where it is in the page
    await settle()

    expectNoError()
    expect(code()).toHaveValue('ab ')
  })

  it('is left together with its group', async () => {
    const user = userEvent.setup()
    render(<Form withGroup />)

    await user.type(code(), 'ab')
    await user.tab()
    await settle()
    expect(screen.getByLabelText('Other')).toHaveFocus()
    expectNoError()

    await user.tab()
    await settle()
    expectError('Code must have at least 3 characters')
  })

  it('refuses to submit the form with a problem, and moves the focus there', async () => {
    const user = userEvent.setup()
    const onSubmit = vi.fn()
    render(<Form onSubmit={onSubmit} />)
    await user.type(code(), 'ab')
    const invalid = vi.fn<(event: Event) => void>()
    document.addEventListener('invalid', invalid, { capture: true, once: true })

    await user.click(screen.getByRole('button', { name: 'Save' }))

    expect(onSubmit).not.toHaveBeenCalled()
    expect(invalid.mock.calls[0][0].defaultPrevented).toBe(true) // without the message of the browser
    expectError('Code must have at least 3 characters')
    expect(code()).toHaveFocus()
    await user.keyboard('c{Enter}')
    expect(onSubmit).toHaveBeenCalledExactlyOnceWith('abc')
  })

  it('moves the focus to the first field with an error, also one of the api', async () => {
    const user = userEvent.setup()
    function TwoFields() {
      const [first, setFirst] = useState('')
      const [second, setSecond] = useState('')
      return (
        <form onSubmit={(event) => event.preventDefault()}>
          <TextField label="First" rules={rules} value={first} onChange={setFirst} error="First is taken" />
          <TextField label="Second" rules={rules} patternText="can only have letters" value={second} onChange={setSecond} />
          <button>Save</button>
        </form>
      )
    }
    render(<TwoFields />)
    await user.type(screen.getByLabelText('Second'), 'ab')

    await user.click(screen.getByRole('button', { name: 'Save' }))

    expect(screen.getByLabelText('First')).toHaveFocus()
    expect(screen.getByLabelText('Second')).toHaveAccessibleDescription('Second must have at least 3 characters')
  })

  it('shows what check finds after leaving the field, and stops Save, after the problems of the rules', async () => {
    const user = userEvent.setup()
    const onSubmit = vi.fn()
    const check = (text: string) => (text === 'taken' || text === 'ab' ? { kind: 'taken', text: 'Code is taken' } : undefined)
    render(<Form check={check} onSubmit={onSubmit} />)

    await user.type(code(), 'ab')
    await user.tab()
    await settle()
    expectError('Code must have at least 3 characters') // the rules first

    await user.clear(code())
    await user.type(code(), 'taken')
    await user.tab()
    await settle()
    expectError('Code is taken')

    await user.click(screen.getByRole('button', { name: 'Save' }))
    expect(onSubmit).not.toHaveBeenCalled()
    expect(code()).toHaveFocus()
  })

  it('shows the error before the focus arrives, so that a screen reader reads it with the field', async () => {
    const user = userEvent.setup()
    render(<Form />)
    await user.type(code(), 'ab')
    let atFocus: { invalid: string | null; describedBy: string } | undefined
    code().addEventListener('focus', () => { atFocus = { invalid: code().getAttribute('aria-invalid'), describedBy: code().getAttribute('aria-describedby') ?? '' } })
    await user.click(screen.getByRole('button', { name: 'Save' })) // the focus leaves the field, and comes back

    expect(code()).toHaveFocus()
    expect(atFocus?.invalid).toBe('true')
    expect(atFocus?.describedBy).toContain(screen.getByRole('alert').id)
  })

  it.each([['Enter', '{Enter}'], ['a click', undefined]])('removes spaces at the start and the end before the form is submitted with %s', async (_, keys) => {
    const user = userEvent.setup()
    const onSubmit = vi.fn()
    render(<Form onSubmit={onSubmit} />)
    await user.type(code(), ' abc ')
    expectNoError()

    if (keys) await user.keyboard(keys)
    else await user.click(screen.getByRole('button', { name: 'Save' }))

    expect(onSubmit).toHaveBeenCalledExactlyOnceWith('abc')
    expect(code()).toHaveValue('abc')
  })

  it('removes spaces at the start and the end when it is left', async () => {
    const user = userEvent.setup()
    render(<Form />)

    await user.type(code(), ' abc ')
    await user.tab()

    expect(code()).toHaveValue('abc')
  })

  it.each([
    ['nothing was typed', '', undefined],
    ['it was emptied', 'a{Backspace}', 'Enter a code'],
    ['only spaces were typed', '  ', 'Enter a code'],
  ])('requires a text after leaving it when %s', async (_, keys, error) => {
    const user = userEvent.setup()
    render(<Form required />)

    await user.click(code())
    if (keys) await user.keyboard(keys)
    expectNoError()
    await user.tab()
    await settle()
    if (error) expectError(error)
    else expectNoError()

    await user.click(screen.getByRole('button', { name: 'Save' }))
    expectError('Enter a code')
  })

  it('does not check a saved text until it is changed, nor a read-only one', async () => {
    const user = userEvent.setup()
    const onSubmit = vi.fn()
    const { unmount } = render(<Form start="A" onSubmit={onSubmit} />)
    await user.click(code())
    await user.tab()
    await settle()
    expectNoError()
    await user.keyboard('{Enter}')
    expect(onSubmit).toHaveBeenCalledExactlyOnceWith('A')
    await user.type(code(), 'B')
    expectError('Code can only have letters')
    unmount()

    render(<Form start=" A " readOnly required onSubmit={onSubmit} />)
    await user.click(screen.getByRole('button', { name: 'Save' }))
    expect(onSubmit).toHaveBeenLastCalledWith(' A ')
  })

  it('waits for the end of a text that an input method is still making', async () => {
    const user = userEvent.setup()
    render(<Form />)
    await user.click(code())

    fireEvent.compositionStart(code())
    fireEvent.change(code(), { target: { value: 'ni h' } })
    expectNoError()
    fireEvent.compositionEnd(code())
    expectError('Code can only have letters')

    fireEvent.compositionStart(code()) // one that is shown stays, so that it isn't read again
    expectError('Code can only have letters')
  })

  it('leaves the other checks of the browser to the browser', async () => {
    const user = userEvent.setup()
    const onSubmit = vi.fn()
    render(<Form type="number" min={5} rules={undefined} onSubmit={onSubmit} />)
    await user.type(code(), '1')
    const invalid = vi.fn<(event: Event) => void>()
    code().addEventListener('invalid', invalid)

    await user.click(screen.getByRole('button', { name: 'Save' }))

    expect(onSubmit).not.toHaveBeenCalled()
    expect(invalid).toHaveBeenCalledOnce()
    expect(invalid.mock.calls[0][0].defaultPrevented).toBe(false)
    expectNoError()
  })
})
