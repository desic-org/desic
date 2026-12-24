import { act, render, screen } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import { http, HttpResponse } from 'msw'
import { useState } from 'react'
import { describe, expect, it, vi } from 'vitest'
import { server } from '../../test/server'
import { ChoiceField } from './ChoiceField'
import type { ChoiceSearch } from './useChoiceSearch'

const search: ChoiceSearch = { filter: 'NameContains', maxLength: 20, orderBy: ['NameMatch', 'Name'], path: '/v1/roles', text: 'name' }
const names: Record<string, string[]> = { '': ['Auditors', 'Billing'], port: ['Support', 'Airport staff'], support: ['Support', 'Support managers'], billing: ['Billing'] }
const saved = vi.fn()

function Example({ given, notChosenText }: { given?: string[]; notChosenText?: string }) {
  const [value, setValue] = useState('')
  return (
    <form
      onSubmit={(event) => {
        event.preventDefault()
        saved(value)
      }}
    >
      <ChoiceField emptyText="Any" given={given} label="Role" notChosenText={notChosenText} search={{ ...search, count: 5 }} value={value} onChange={setValue} />
      <output>{value}</output>
      <button>Save</button>
    </form>
  )
}

// an api that answers a text when the test says so, or at once; the id of a role is its name with "id-" in front
function start({ props = {}, totalCount, waits = [] }: { props?: Parameters<typeof Example>[0]; totalCount?: number; waits?: string[] } = {}) {
  saved.mockClear()
  const requests: string[] = []
  const answers: Record<string, () => void> = {}
  server.use(
    http.get('/api/v1/roles', async ({ request }) => {
      const query = new URL(request.url).searchParams
      const text = query.get('NameContains') ?? ''
      requests.push(query.toString())
      if (waits.includes(text)) await new Promise<void>((resolve) => (answers[text] = resolve))
      const items = (names[text.toLowerCase()] ?? []).map((name) => ({ id: `id-${name}`, name }))
      return HttpResponse.json({ items, startIndex: 0, totalCount: totalCount ?? items.length })
    }),
  )
  render(<Example {...props} />)
  return { answers, requests, user: userEvent.setup() }
}

const field = () => screen.getByRole('combobox', { name: 'Role' })
const options = () => screen.queryAllByRole('option').map((x) => x.textContent)
const value = () => screen.getByRole('status').textContent
const active = () => document.getElementById(field().getAttribute('aria-activedescendant') ?? '')?.textContent
const wait = (ms: number) => act(() => new Promise((resolve) => setTimeout(resolve, ms)))

describe('ChoiceField that searches in the api', () => {
  it('loads nothing before it is opened, and then asks once for what was typed', async () => {
    const { requests, user } = start()
    await user.tab()
    expect(field()).toHaveFocus()
    await wait(300)
    expect(requests).toEqual([])

    await user.click(field())
    await vi.waitFor(() => expect(options()).toEqual(['Any', 'Auditors', 'Billing']))
    await user.keyboard('  Support ')
    await vi.waitFor(() => expect(options()).toEqual(['Support', 'Support managers']))

    expect(requests).toEqual(['Count=5&IncludeTotalCount=true&OrderBy=NameMatch&OrderBy=Name', 'Count=5&IncludeTotalCount=true&OrderBy=NameMatch&OrderBy=Name&NameContains=Support'])
    expect(field()).toHaveAttribute('maxlength', '20')
  })

  it('shows what the api found, in its order, also when the words do not start with the text', async () => {
    const { user } = start()
    await user.tab()
    await user.keyboard('port')
    await vi.waitFor(() => expect(options()).toEqual(['Support', 'Airport staff']))
    expect(active()).toBe('Support')
  })

  it('never chooses from an older answer with Enter: not while waiting for the last key, nor while the api searches', async () => {
    const { answers, user } = start({ waits: ['support'] })
    await user.click(field())
    await vi.waitFor(() => expect(options()).toEqual(['Any', 'Auditors', 'Billing']))

    await user.keyboard('support{Enter}')
    expect(options()).toEqual(['Loading...'])
    expect(active()).toBe('Loading...') // read by screen readers
    await vi.waitFor(() => expect(answers.support).toBeDefined())
    await user.keyboard('{Enter}')
    expect(options()).toEqual(['Loading...'])
    expect(value()).toBe('')
    expect(saved).not.toHaveBeenCalled()

    answers.support()
    await vi.waitFor(() => expect(options()).toEqual(['Support', 'Support managers']))
    await user.keyboard('{Enter}')
    expect(value()).toBe('id-Support')
  })

  it('ignores an answer that arrives after typing something else', async () => {
    const { answers, user } = start({ waits: ['port'] })
    await user.tab()
    await user.keyboard('port')
    await vi.waitFor(() => expect(answers.port).toBeDefined())
    await user.clear(field())
    await user.keyboard('billing')
    answers.port()
    await wait(100)
    expect(options()).toEqual(['Loading...'])
    await vi.waitFor(() => expect(options()).toEqual(['Billing']))
  })

  it('asks the api again when it is opened again, without the earlier entries', async () => {
    const { answers, requests, user } = start({ waits: [''] })
    await user.click(field())
    await vi.waitFor(() => expect(requests).toHaveLength(1))
    answers['']()
    await vi.waitFor(() => expect(options()).toEqual(['Any', 'Auditors', 'Billing']))
    await user.keyboard('{Escape}{ArrowDown}')
    expect(options()).toEqual(['Loading...'])
    await vi.waitFor(() => expect(requests).toHaveLength(2))
    expect(options()).toEqual(['Loading...'])
    answers['']()
    await vi.waitFor(() => expect(options()).toEqual(['Any', 'Auditors', 'Billing']))
  })

  it('shows the name of what was chosen, also when the api no longer returns it', async () => {
    const { user } = start()
    await user.tab()
    await user.keyboard('support')
    await user.click(await screen.findByRole('option', { name: 'Support managers' }))
    expect(field()).toHaveValue('Support managers')

    await user.click(field())
    await vi.waitFor(() => expect(options()).toEqual(['Any', 'Auditors', 'Billing']))
    expect(field()).toHaveValue('Support managers')
    await user.keyboard('billing{Tab}')
    expect(field()).toHaveValue('Support managers')
    expect(value()).toBe('id-Support managers')
  })

  it('shows an entry that is already given, but never chooses it, nor the next one', async () => {
    const { user } = start({ props: { given: ['id-Support'] } })
    await user.tab()
    await user.keyboard('support')
    await vi.waitFor(() => expect(options()).toEqual(['SupportAlready given', 'Support managers']))

    await user.keyboard('{Enter}')
    const given = screen.getByRole('option', { name: /^Support ?Already given$/ })
    await user.click(given)
    expect(value()).toBe('')
    expect(given).toHaveAttribute('aria-disabled', 'true')
    await user.keyboard('{ArrowDown}{Enter}')
    expect(value()).toBe('id-Support managers')
  })

  it.each([
    ['', ['Any', 'Auditors', 'Billing']],
    ['support', ['Support', 'Support managers']],
  ])('says in the last line that there are more for "%s", which can not be chosen', async (text, expected) => {
    const { user } = start({ totalCount: 6 })
    await user.click(field())
    if (text) await user.keyboard(text)
    const more = 'There are more, type to find them'
    await vi.waitFor(() => expect(options()).toEqual([...expected, more]))

    await user.keyboard('{PageDown}')
    expect(active()).toBe(more)
    await user.keyboard('{Enter}')
    await user.click(screen.getByRole('option', { name: more }))
    expect(value()).toBe('')
    expect(options()).toEqual([...expected, more])
  })

  it('says that nothing was found, or that it could not be loaded', async () => {
    const { user } = start()
    await user.tab()
    await user.keyboard('atlantis')
    await vi.waitFor(() => expect(options()).toEqual(['Nothing found']))

    server.use(http.get('/api/v1/roles', () => HttpResponse.json({}, { status: 500 })))
    await user.keyboard('x')
    await vi.waitFor(() => expect(options()).toEqual(['The list could not be loaded']))
    await user.keyboard('{Enter}')
    expect(value()).toBe('')
  })
})

describe('ChoiceField with notChosenText', () => {
  const props = { notChosenText: 'Choose a role' }

  async function chooseBilling(user: ReturnType<typeof userEvent.setup>) {
    await user.click(field())
    await user.click(await screen.findByRole('option', { name: 'Billing' }))
  }

  it('refuses the form after typing a text without choosing something for it, also when something was chosen earlier', async () => {
    const { user } = start({ props })
    await chooseBilling(user)
    await user.keyboard('support')
    expect(screen.queryByRole('alert')).not.toBeInTheDocument()
    await user.click(screen.getByRole('button', { name: 'Save' }))

    expect(saved).not.toHaveBeenCalled()
    expect(field()).toHaveAccessibleDescription('Choose a role')
    expect(field()).toHaveValue('support')
    expect(field()).toHaveFocus()
    await user.keyboard('{ArrowDown}')
    await vi.waitFor(() => expect(options()).toEqual(['Support', 'Support managers']))
    expect(active()).toBe('Support')
    await user.keyboard('{Enter}')
    expect(screen.queryByRole('alert')).not.toBeInTheDocument()
    await user.click(screen.getByRole('button', { name: 'Save' }))
    expect(saved.mock.calls).toEqual([['id-Support']])
  })

  it.each([
    ['Escape', '{Escape}', 'id-Billing', 'Billing'],
    ['emptying it', '{Backspace}', '', 'Any'],
  ])('accepts it again after %s', async (_, keys, expected, text) => {
    const { user } = start({ props })
    await chooseBilling(user)
    await user.keyboard('support')
    await user.click(screen.getByRole('button', { name: 'Save' }))
    expect(field()).toHaveValue('support')

    await user.keyboard(keys)
    await user.click(screen.getByRole('button', { name: 'Save' }))
    expect(saved.mock.calls).toEqual([[expected]])
    expect(field()).toHaveValue(text)
  })
})
