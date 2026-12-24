import { act, fireEvent, render, screen } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import { afterEach, describe, expect, it, vi } from 'vitest'
import { CopyButton } from './CopyButton'

// with fake timers
const wait = (time: number) => act(() => vi.advanceTimersByTimeAsync(time))
async function click() {
  fireEvent.click(screen.getByRole('button'))
  await wait(0)
}

describe('CopyButton', () => {
  afterEach(() => {
    vi.useRealTimers()
    vi.restoreAllMocks()
  })

  it.each([
    ['the value', undefined, 'Copy ada@example.com'],
    ['its label, when it has one', 'id', 'Copy id'],
  ])('copies the value, and is named by %s', async (_, label, name) => {
    const user = userEvent.setup() // also gives the browser of the tests a clipboard
    render(<CopyButton label={label} value="ada@example.com" />)
    expect(screen.getByRole('status')).toBeEmptyDOMElement()

    await user.click(screen.getByRole('button', { name }))

    expect(await screen.findByText('Copied')).toBe(screen.getByRole('status'))
    expect(screen.getByRole('status')).toHaveClass('visually-hidden') // the check mark shows it
    expect(await navigator.clipboard.readText()).toBe('ada@example.com')
    expect(screen.getByRole('button', { name })).toHaveFocus()
  })

  it('says so when the browser refuses it, until the next click', async () => {
    userEvent.setup()
    vi.useFakeTimers()
    vi.spyOn(navigator.clipboard, 'writeText').mockRejectedValueOnce(new DOMException('', 'NotAllowedError'))
    render(<CopyButton value="ada@example.com" />)

    await click()
    await wait(60_000)
    expect(screen.getByText('Not copied')).not.toHaveClass('visually-hidden')

    await click()
    expect(screen.getByText('Copied')).toBeInTheDocument()
  })

  it('only says it and shows a check mark for a moment, and says it again after another click', async () => {
    userEvent.setup()
    vi.useFakeTimers()
    render(<CopyButton value="ada@example.com" />)
    const status = screen.getByRole('status')
    const getIcon = () => document.querySelector('path')?.getAttribute('d')
    const copyIcon = getIcon()

    await click()
    expect(getIcon()).not.toBe(copyIcon)
    await wait(2000)
    const texts: (string | null)[] = []
    const observer = new MutationObserver(() => texts.push(status.textContent))
    observer.observe(status, { characterData: true, childList: true, subtree: true })
    await click()
    expect(texts).toEqual(['', 'Copied']) // screen readers only read a text that changes
    observer.disconnect()
    await wait(2000)
    expect(status).toHaveTextContent('Copied')

    await wait(1000)
    expect(status).toBeEmptyDOMElement()
    expect(getIcon()).toBe(copyIcon)
  })
})
