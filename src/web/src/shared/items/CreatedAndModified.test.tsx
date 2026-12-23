import { screen } from '@testing-library/react'
import { describe, expect, it } from 'vitest'
import { renderPage } from '../../test/renderPage'
import { createDateFormats, DateFormats } from '../dates/dateFormats'
import { CreatedAndModified } from './CreatedAndModified'
import { ItemPages } from './itemPages'

const alice = { id: '7', name: 'alice', type: { key: 'user', name: 'User' } }
const system = { id: '1', name: 'System', type: { key: 'labl', name: 'Label' } }

// only users have a page here
function renderRows(created: object, modified: object, address = '/') {
  const item = { created: { by: created, on: '2026-12-09T14:58:00Z' }, modified: { by: modified, on: '2026-12-18T09:05:00Z' } } as Parameters<typeof CreatedAndModified>[0]['item']
  renderPage(
    <DateFormats value={createDateFormats({ locale: 'nl-NL', timeZone: 'UTC' })}>
      <ItemPages value={(type, id) => (type === 'user' ? `/users/${id}` : undefined)}>
        <dl>
          <CreatedAndModified item={item} />
        </dl>
      </ItemPages>
    </DateFormats>,
    address,
  )
}
const textOf = (name: string) => screen.getByText(name).nextElementSibling?.textContent

describe('CreatedAndModified', () => {
  it('shows when and by whom, with a link that says what it leads to', () => {
    renderRows(alice, system)

    expect(textOf('Created')).toBe('9 dec 2026, 14:58 by alice')
    expect(textOf('Modified')).toBe('18 dec 2026, 09:05 by System')
    expect(screen.getAllByRole('link').map((x) => [x.getAttribute('aria-label'), x.getAttribute('href')])).toEqual([['User alice', '/users/7']])
  })

  it('shows no link on the page of the user who did it', () => {
    renderRows(alice, alice, '/users/7')

    expect(textOf('Created')).toMatch(/ by alice$/)
    expect(screen.queryByRole('link')).not.toBeInTheDocument()
  })

  it('shows the type and never the id when there is no name', () => {
    renderRows({ ...alice, name: undefined }, { ...system, name: null })

    expect(textOf('Created')).toMatch(/ by User$/)
    expect(textOf('Modified')).toMatch(/ by Label$/)
  })
})
