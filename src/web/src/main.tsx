import { StrictMode } from 'react'
import { createRoot } from 'react-dom/client'
import { createBrowserRouter } from 'react-router'
import { RouterProvider } from 'react-router/dom'
import './index.css'
import App from './app/App.tsx'
import { ErrorBoundary } from './app/ErrorBoundary.tsx'

// one route for everything, because only a router that is created like this can ask before leaving a page (useLeaveQuestion); Layout has the routes of the pages
// with the message of the site, because the router would otherwise show its own one, with technical details, for an error outside of the pages
const router = createBrowserRouter([{ path: '*', element: <ErrorBoundary><App /></ErrorBoundary> }])

// errors caught by ErrorBoundary are otherwise only logged; this way they are handled like all others, e.g. by monitoring tools and the end-to-end tests
createRoot(document.getElementById('root')!, { onCaughtError: (error) => reportError(error) }).render(
  <StrictMode>
    {/* without transitions, so that a second fast click sees what the first one changed in the address */}
    <RouterProvider router={router} useTransitions={false} />
  </StrictMode>,
)
