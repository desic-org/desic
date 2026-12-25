import { act, render } from '@testing-library/react'
import type { ReactElement } from 'react'
import { BrowserRouter } from 'react-router'
import type { UserPreferences } from '../api'
import { PreferencesProvider } from '../shared/preferences/PreferencesProvider'

// renders at an address, like main.tsx does, and with the preferences of the user, like App does; setup.ts resets the address after each test
export function renderPage(ui: ReactElement, address = '/', preferences: UserPreferences = { lists: [] }) {
  window.history.replaceState(null, '', address)
  return render(
    <BrowserRouter useTransitions={false}>
      <PreferencesProvider saved={preferences}>{ui}</PreferencesProvider>
    </BrowserRouter>,
  )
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
