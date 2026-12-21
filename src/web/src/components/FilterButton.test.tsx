import { fireEvent, render, screen } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import { describe, expect, it, vi } from 'vitest'
import { createdFilters } from '../filters'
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

  it.each([
    ['only a day', undefined, '2026-12-09', '', '2026-12-09'],
    ['a day and a time', undefined, '2026-12-09', '14:30', '2026-12-09T14:30'],
    ['another time', '2026-12-09T14:30', '2026-12-09', '09:05', '2026-12-09T09:05'],
    ['a day without its time', '2026-12-09T14:30', '2026-12-09', '', '2026-12-09'],
    ['no day anymore, whatever the time is', '2026-12-09T14:30', '', undefined, undefined],
  ])('applies %s', async (_, value, day, time, expected) => {
    const user = userEvent.setup()
    const onApply = vi.fn()
    render(<FilterButton filters={createdFilters.slice(0, 1)} name="invoices" values={{ CreatedOnMin: value }} onApply={onApply} />)
    await user.click(screen.getByRole('button', { name: /^Filter/ }))
    expect(screen.getByLabelText('Created from')).toHaveFocus()
    expect(screen.getByLabelText('Created from')).toHaveValue(value?.slice(0, 10) ?? '')
    expect(screen.getByLabelText('Time (optional)')).toHaveValue(value?.slice(11) ?? '')

    fireEvent.change(screen.getByLabelText('Created from'), { target: { value: day } })
    if (time !== undefined) fireEvent.change(screen.getByLabelText('Time (optional)'), { target: { value: time } })
    await user.click(screen.getByRole('button', { name: 'Apply' }))

    expect(onApply).toHaveBeenCalledExactlyOnceWith({ CreatedOnMin: expected })
  })

  it('only asks for a time when there is a day, and refuses a year of two digits', async () => {
    const user = userEvent.setup()
    const onApply = vi.fn()
    render(<FilterButton filters={createdFilters} name="invoices" values={{}} onApply={onApply} />)
    await user.click(screen.getByRole('button', { name: 'Filter' }))
    expect(screen.getByLabelText('Time (optional)')).toBeDisabled()
    expect(screen.getByLabelText('Time (optional)')).toHaveAccessibleDescription('Created from') // a screen reader says which day it belongs to

    fireEvent.change(screen.getByLabelText('Created from'), { target: { value: '0026-12-09' } })
    expect(screen.getByLabelText('Time (optional)')).toBeEnabled()
    await user.click(screen.getByRole('button', { name: 'Apply' }))

    expect(onApply).not.toHaveBeenCalled()
    expect(screen.getByLabelText('Created from')).toBeInvalid()
  })
})
