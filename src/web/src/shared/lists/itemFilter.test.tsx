import { act, fireEvent, render, screen } from '@testing-library/react'
import userEvent, { type UserEvent } from '@testing-library/user-event'
import { http, HttpResponse } from 'msw'
import { describe, expect, it, vi } from 'vitest'
import { roleSearch } from '../../roles/roleSearch'
import { server } from '../../test/server'
import { FilterBadges } from './FilterBadges'
import { FilterButton } from './FilterButton'
import type { Filter } from './filters'

const [supportId, editorsId] = ['019b0000-0000-7000-8000-000000000001', '019b0000-0000-7000-8000-000000000002']
const roles = [{ id: editorsId, name: 'Editors' }, { id: supportId, name: 'Support' }]
const filters: Filter[] = [{ kind: 'item', label: 'Role', property: 'RoleId', search: roleSearch }, { kind: 'yesNo', label: 'Active', property: 'IsActive' }]

// answers the requests for roles; the ones for the name of a role when the test says so, if it waits
function startApi({ wait = false }: { wait?: boolean } = {}) {
  const requests: string[] = []
  const answers: Record<string, () => void> = {}
  server.use(
    http.get('/api/v1/roles', ({ request }) => {
      const { search, searchParams } = new URL(request.url)
      requests.push(search)
      const items = roles.filter((role) => role.name.toLowerCase().includes((searchParams.get('NameContains') ?? '').toLowerCase()))
      return HttpResponse.json({ items, startIndex: 0, totalCount: items.length })
    }),
    http.get<{ id: string }>('/api/v1/roles/:id', async ({ params: { id } }) => {
      requests.push(id)
      if (wait) await new Promise<void>((resolve) => (answers[id] = resolve))
      return HttpResponse.json(roles.find((role) => role.id === id))
    }),
  )
  return { answers, requests }
}

const field = () => screen.getByRole('combobox', { name: 'Role' })
const options = () => screen.queryAllByRole('option').filter((x) => x.closest('[role="listbox"]')).map((x) => x.textContent)

describe('the panel of a filter by an item', () => {
  async function open(RoleId?: string) {
    const user = userEvent.setup()
    const onApply = vi.fn()
    render(<FilterButton filters={filters} name="users" values={{ IsActive: true, RoleId }} onApply={onApply} />)
    await user.click(screen.getByRole('button', { name: /^Filter/ }))
    await user.click(screen.getByRole('combobox', { name: 'Filter by' })) // the panel starts with the cursor in the value
    await user.tab()
    expect(field()).toHaveFocus()
    return { apply: () => user.click(screen.getByRole('button', { name: 'Apply' })), onApply, user }
  }

  it('applies the id of the best match, chosen with only the keyboard', async () => {
    const { requests } = startApi()
    const { onApply, user } = await open()
    expect(field()).toHaveValue('Any')
    expect(requests).toEqual([]) // nothing before the field is used, since the panel can be opened for another filter

    await user.keyboard('support')
    await vi.waitFor(() => expect(options()).toEqual(['Support']))
    await user.keyboard('{Enter}')
    expect(onApply).not.toHaveBeenCalled()
    expect(field()).toHaveValue('Support')
    await user.keyboard('{Enter}')

    expect(onApply.mock.calls).toEqual([[{ IsActive: true, RoleId: supportId }]])
    expect(requests.at(-1)).toBe('?Count=5&IncludeTotalCount=true&OrderBy=NameMatch&OrderBy=Name&NameContains=support')
  })

  it.each([undefined, editorsId])('refuses a text for which nothing was chosen, also when the list was filtered by another role: %s', async (applied) => {
    startApi()
    const { apply, onApply, user } = await open(applied)

    await user.keyboard('support')
    await apply()

    expect(onApply).not.toHaveBeenCalled()
    expect(field()).toHaveFocus()
    expect(field()).toHaveValue('support')
    expect(field()).toHaveAccessibleDescription('Choose a role')
  })

  it.each<[string, (user: UserEvent) => Promise<void>, string | undefined]>([
    ['keeps the role when nothing was changed', async () => {}, editorsId],
    ['removes it when the field was emptied', (user) => user.keyboard('{Backspace}'), undefined],
    [
      'removes it when "Any" was chosen',
      async (user) => {
        await user.keyboard('{ArrowDown}')
        await vi.waitFor(() => expect(options()).toEqual(['Any', 'Editors', 'Support']))
        await user.keyboard('{ArrowUp}{Enter}')
      },
      undefined,
    ],
  ])('%s', async (_, change, expected) => {
    startApi()
    const { apply, onApply, user } = await open(editorsId)
    await vi.waitFor(() => expect(field()).toHaveValue('Editors'))

    await change(user)
    await apply()

    expect(onApply.mock.calls).toEqual([[{ IsActive: true, RoleId: expected }]])
  })

  it('closes the suggestions with Escape, and only the next time the panel', async () => {
    startApi()
    const { user } = await open(editorsId)
    await vi.waitFor(() => expect(field()).toHaveValue('Editors'))
    await user.keyboard('support')
    await vi.waitFor(() => expect(options()).toEqual(['Support']))

    fireEvent.keyDown(field(), { isComposing: true, key: 'Escape' }) // for the window of an input method, e.g. for Japanese
    expect(options()).toEqual(['Support'])
    await user.keyboard('{Escape}')
    expect(options()).toEqual([])
    expect(field()).toHaveValue('Editors')
    await user.keyboard('{Escape}')
    expect(screen.queryByRole('search')).not.toBeInTheDocument()
  })

  it('stays open after choosing with a screen reader, whose click comes without the other events of a mouse', async () => {
    startApi()
    render(<FilterButton filters={filters} name="users" values={{}} onApply={() => {}} />)
    const user = userEvent.setup()
    await user.tab()
    await user.keyboard('{Enter}support')
    const option = await screen.findByRole('option', { name: 'Support' })
    screen.getByRole('search').parentElement!.addEventListener('click', () => option.remove()) // in a browser it is gone before the click arrives at the document

    fireEvent.click(option)

    expect(field()).toHaveValue('Support')
  })

  it('shows the name of the role in the address, and typing replaces it, also when it arrives after the focus', async () => {
    const { answers } = startApi({ wait: true })
    const { user } = await open(editorsId)
    expect(field()).toHaveValue('...')
    await vi.waitFor(() => expect(answers[editorsId]).toBeDefined())
    answers[editorsId]()
    await vi.waitFor(() => expect(field()).toHaveValue('Editors'))

    await user.keyboard('s')
    expect(field()).toHaveValue('s')
  })
})

describe('the badge of a filter by an item', () => {
  const badges = (RoleId: string, onChange = () => {}) => <FilterBadges filters={filters} values={{ RoleId }} onChange={onChange} />
  const badge = () => screen.getByRole('listitem').textContent

  it('only shows a name for its own id, not the one of the previous role while the next one is loading', async () => {
    const { answers } = startApi({ wait: true })
    const { rerender } = render(badges(supportId))
    expect(badge()).toBe('Role: ...')
    await vi.waitFor(() => expect(answers[supportId]).toBeDefined())
    answers[supportId]()
    await vi.waitFor(() => expect(badge()).toBe('Role: Support'))

    rerender(badges(editorsId))
    expect(badge()).toBe('Role: ...')
    await vi.waitFor(() => expect(answers[editorsId]).toBeDefined())
    expect(badge()).toBe('Role: ...')
    answers[editorsId]()
    await vi.waitFor(() => expect(badge()).toBe('Role: Editors'))

    rerender(badges(supportId)) // as after going back
    expect(badge()).toBe('Role: ...')
    await act(() => new Promise((resolve) => setTimeout(resolve, 50))) // the new request
    answers[supportId]()
    await vi.waitFor(() => expect(badge()).toBe('Role: Support'))
  })

  it.each([
    [404, 'Role: not found'],
    [403, 'Role: name unknown'],
    [500, 'Role: name unknown'],
  ])('says after a %d that it is "%s", also in the button that removes it', async (status, expected) => {
    server.use(http.get('/api/v1/roles/:id', () => HttpResponse.json({}, { status })))
    const onChange = vi.fn()
    render(badges(supportId, onChange))
    await vi.waitFor(() => expect(badge()).toBe(expected))

    await userEvent.setup().click(screen.getByRole('button', { name: `Remove filter ${expected}` }))
    expect(onChange.mock.calls).toEqual([[{ RoleId: undefined }]])
  })
})
