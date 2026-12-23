import { fireEvent } from '@testing-library/react'
import { describe, expect, it, vi } from 'vitest'
import { afterClick } from './afterClick'

const settle = () => new Promise((resolve) => setTimeout(resolve, 5))

describe('afterClick', () => {
  it.each(['pointerup', 'pointercancel', 'dragend'])('waits until a press of the main button ends with %s', async (end) => {
    const callback = vi.fn()
    fireEvent.pointerDown(document.body, { button: 0 })

    afterClick(callback)
    await settle()
    expect(callback).not.toHaveBeenCalled()

    fireEvent(document.body, new Event(end, { bubbles: true }))
    await settle()
    expect(callback).toHaveBeenCalledOnce()
  })

  it('does not wait for another button, which gives no click', async () => {
    const callback = vi.fn()
    fireEvent.pointerDown(document.body, { button: 2 })

    afterClick(callback)
    await settle()

    expect(callback).toHaveBeenCalledOnce()
    fireEvent.pointerUp(document.body, { button: 2 })
  })
})
