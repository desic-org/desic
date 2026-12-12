import { act, render } from '@testing-library/react'
import type { ReactElement } from 'react'
import { BrowserRouter } from 'react-router'

// renders at an address, like main.tsx does; setup.ts resets the address after each test
export function renderPage(ui: ReactElement, address = '/') {
  window.history.replaceState(null, '', address)
  return render(<BrowserRouter useTransitions={false}>{ui}</BrowserRouter>)
}

// the browser's back and forward buttons; resolves when the application has been told
export function go(direction: 'back' | 'forward') {
  return act(
    () =>
      new Promise<void>((resolve) => {
        window.addEventListener('popstate', () => resolve(), { once: true })
        if (direction === 'back') window.history.back()
        else window.history.forward()
      }),
  )
}
