import { render, screen } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import { describe, expect, it } from 'vitest'
import { FilterButton } from './FilterButton'

// the rest is covered by the tests of the lists, which all have several filters
describe('FilterButton', () => {
  it('does not ask which filter when there is only one', async () => {
    const user = userEvent.setup()
    render(<FilterButton filters={[{ kind: 'yesNo', label: 'Paid', property: 'IsPaid' }]} name="invoices" values={{}} onApply={() => {}} />)

    await user.click(screen.getByRole('button', { name: 'Filter' }))

    expect(screen.getByRole('combobox', { name: 'Paid' })).toHaveFocus()
    expect(screen.queryByRole('combobox', { name: 'Filter by' })).not.toBeInTheDocument()
  })
})
