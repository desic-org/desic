import { describe, expect, it } from 'vitest'
import { formatPhoneNumber } from './phoneNumbers'

describe('formatPhoneNumber', () => {
  it.each([
    ['+442079460958', '+44 20 7946 0958'],
    ['+15550199999', '+1 555 019 9999'], // not an existing number
    ['+80012345678', '+800 1234 5678'], // not of a country
    ['+441234', '+44 1234'], // impossible
    ['+999123456', '+999123456'], // no known code
    ['+4402079460958', '+4402079460958'], // the package would leave out the first 0
  ])('shows %s as %s', (number, expected) => {
    expect(formatPhoneNumber(number)).toBe(expected)
  })
})
