import { StrictMode } from 'react'
import { createRoot } from 'react-dom/client'
import { BrowserRouter } from 'react-router'
import './index.css'
import App from './app/App.tsx'

// errors caught by ErrorBoundary are otherwise only logged; this way they are handled like all others, e.g. by monitoring tools and the end-to-end tests
createRoot(document.getElementById('root')!, { onCaughtError: (error) => reportError(error) }).render(
  <StrictMode>
    {/* without transitions, so that a second fast click sees what the first one changed in the address */}
    <BrowserRouter useTransitions={false}>
      <App />
    </BrowserRouter>
  </StrictMode>,
)
