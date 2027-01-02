import { render } from '@testing-library/react'
import { expect, it } from 'vitest'
import { idColumn } from './dateColumns'

it('lets an id break after each hyphen, which Firefox does not do itself, so that a list fits on a phone', () => {
  const { container } = render(idColumn.value({ id: '00000005-0000-8000-8000-000000000249' }))

  expect(container.innerHTML).toBe('<span class="id">00000005-<wbr>0000-<wbr>8000-<wbr>8000-<wbr>000000000249</span>')
  expect(container).toHaveTextContent(/^00000005-0000-8000-8000-000000000249$/)
})
