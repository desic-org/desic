import { render } from '@testing-library/react'
import type { ReactElement } from 'react'
import { BrowserRouter } from 'react-router'

// renders at an address, like main.tsx does; setup.ts resets the address after each test
export function renderPage(ui: ReactElement, address = '/') {
  window.history.replaceState(null, '', address)
  return render(<BrowserRouter useTransitions={false}>{ui}</BrowserRouter>)
}
