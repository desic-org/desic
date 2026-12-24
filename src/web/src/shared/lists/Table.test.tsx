import { render, screen } from '@testing-library/react'
import { expect, it } from 'vitest'
import { Table } from './Table'

// the stylesheet does the rest
it('marks the cells with a button, also an empty one, so that a card shows them without their label', () => {
  render(
    <Table
      cards
      columns={[
        { label: 'Name', value: ({ id }) => id },
        { isAction: true, label: 'Remove', value: ({ id }) => id === 'a' && <button>Remove {id}</button> },
      ]}
      items={[{ id: 'a' }, { id: 'b' }]}
    />,
  )

  expect(screen.getAllByRole('cell').map((x) => [x.className, x.textContent])).toEqual([['', 'a'], ['action', 'Remove a'], ['', 'b'], ['action', '']])
  expect(screen.getByRole('table')).toHaveClass('cards')
})
