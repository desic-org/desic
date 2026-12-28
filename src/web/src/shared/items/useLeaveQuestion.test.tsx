import { act, fireEvent, screen } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import { http, HttpResponse } from 'msw'
import { useState } from 'react'
import { Link, Route, Routes, useNavigate } from 'react-router'
import { expect, test, vi } from 'vitest'
import { getApi, getUrl } from '../../api'
import { go, renderPage } from '../../test/renderPage'
import { server } from '../../test/server'
import { useLeaveQuestion } from './useLeaveQuestion'

const question = "You have changes that aren't saved. Leave this page?"

function Page() {
  const [count, setCount] = useState(0)
  const { allowLeaving, element } = useLeaveQuestion(count > 0)
  const navigate = useNavigate()
  return (
    <>
      <h1 tabIndex={-1}>Page</h1>
      <p>{count} changes</p>
      <button onClick={() => setCount(count + 1)}>Change</button>
      <button onClick={() => setCount(0)}>Undo</button>
      <button
        onClick={() => {
          allowLeaving()
          void navigate('/other')
        }}
      >
        Save
      </button>
      <button
        onClick={() => {
          allowLeaving()
          void navigate(-1)
        }}
      >
        Cancel
      </button>
      <Link to="/page?filter=1">Filter</Link>
      <Link to="/other">Other</Link>
      {element}
    </>
  )
}

// opens the page from another one, so that there is a step back
async function openPage() {
  const user = userEvent.setup()
  renderPage(
    <Routes>
      <Route path="/page" element={<Page />} />
      <Route path="/other" element={<Link to="/page">Other page</Link>} />
    </Routes>,
    '/other',
  )
  await user.click(screen.getByRole('link', { name: 'Other page' }))
  return user
}

const click = (user: Awaited<ReturnType<typeof openPage>>, role: 'button' | 'link', name: string) => user.click(screen.getByRole(role, { name }))

async function setMode(mode: 'Down' | 'Normal') {
  server.use(http.get('/api/v1/permissions', () => HttpResponse.json({ items: [] }, { headers: { 'System-Mode': mode } })))
  await act(() => getApi(getUrl('/v1/permissions')))
}

test('leaves without a question when nothing has changed', async () => {
  const user = await openPage()
  await click(user, 'link', 'Other')
  expect(screen.getByRole('link', { name: 'Other page' })).toBeInTheDocument()
})

test('asks for a link, and stays with the focus where it was or leaves', async () => {
  const user = await openPage()
  await click(user, 'button', 'Change')

  await click(user, 'link', 'Other')
  expect(screen.getByText(question)).toHaveFocus()
  expect(window.location.pathname).toBe('/page')
  await click(user, 'button', 'Stay')
  expect(screen.queryByText(question)).not.toBeInTheDocument()
  expect(screen.getByText('1 changes')).toBeInTheDocument()
  expect(screen.getByRole('link', { name: 'Other' })).toHaveFocus()

  await click(user, 'link', 'Other')
  await click(user, 'button', 'Leave')
  expect(screen.getByRole('link', { name: 'Other page' })).toBeInTheDocument()
  expect(window.location.pathname).toBe('/other')
})

test('asks for the back button', async () => {
  const user = await openPage()
  await click(user, 'button', 'Change')

  await go('back')
  expect(await screen.findByText(question)).toHaveFocus()
  await click(user, 'button', 'Stay')
  expect(window.location.pathname).toBe('/page')

  await go('back')
  await screen.findByText(question)
  await click(user, 'button', 'Leave')
  expect(await screen.findByRole('link', { name: 'Other page' })).toBeInTheDocument()
})

test('does not ask when only the query changes', async () => {
  const user = await openPage()
  await click(user, 'button', 'Change')
  await click(user, 'link', 'Filter')
  expect(screen.queryByText(question)).not.toBeInTheDocument()
  expect(window.location.search).toBe('?filter=1')
  expect(screen.getByText('1 changes')).toBeInTheDocument()
})

test.each(['Save', 'Cancel'])('does not ask when the page itself opens another one with %s', async (name) => {
  const user = await openPage()
  await click(user, 'button', 'Change')
  await click(user, 'button', name)
  expect(await screen.findByRole('link', { name: 'Other page' })).toBeInTheDocument()
})

test('stops asking when there is nothing to lose anymore', async () => {
  const user = await openPage()
  await click(user, 'button', 'Change')
  await click(user, 'link', 'Other')
  await click(user, 'button', 'Undo')
  expect(screen.queryByText(question)).not.toBeInTheDocument()
  await click(user, 'button', 'Change')
  expect(screen.queryByText(question)).not.toBeInTheDocument()
})

test('the back button stays on the page without a question while the system is down, also after that', async () => {
  const user = await openPage()
  await click(user, 'button', 'Change')
  await setMode('Down')

  await go('back')
  expect(screen.queryByText(question)).not.toBeInTheDocument()
  await vi.waitFor(() => expect(window.location.pathname).toBe('/page'))
  await setMode('Normal')
  expect(screen.queryByText(question)).not.toBeInTheDocument()

  await go('back')
  expect(await screen.findByText(question)).toHaveFocus()
})

test('lets the browser ask before the tab is closed or loaded again only while something is not saved', async () => {
  const user = await openPage()
  const isAsked = () => !fireEvent(window, new Event('beforeunload', { cancelable: true }))
  expect(isAsked()).toBe(false)
  await click(user, 'button', 'Change')
  expect(isAsked()).toBe(true)
  await click(user, 'button', 'Undo')
  expect(isAsked()).toBe(false)
})
