import { act, render } from '@testing-library/react'
import type { ReactElement } from 'react'
import { createBrowserRouter, type DataRouter } from 'react-router'
import { RouterProvider } from 'react-router/dom'
import type { UserPreferences } from '../api'
import { PreferencesProvider } from '../shared/preferences/PreferencesProvider'

let router: DataRouter | undefined

// renders at an address, like main.tsx does, and with the preferences of the user, like App does; setup.ts resets the address after each test
export function renderPage(ui: ReactElement, address = '/', preferences: UserPreferences = { lists: [] }) {
  router?.dispose() // the one of the previous test still listens to the address
  window.history.replaceState(null, '', address)
  router = createBrowserRouter([{ path: '*', element: <PreferencesProvider saved={preferences}>{ui}</PreferencesProvider> }])
  return render(<RouterProvider router={router} useTransitions={false} />)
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
