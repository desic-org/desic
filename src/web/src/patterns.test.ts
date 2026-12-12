import { describe, expect, it } from 'vitest'
import openApi from '../openapi.json'

// the name pattern is validated by .NET and also sent to clients in the OpenAPI document, so a browser must read it the same way
// (without the "u" flag, as a pattern attribute or the default RegExp does); the rows are those of the .NET tests (PersonTests.RegexName_Value_ExpectedResult)
// written as escapes, never as the characters themselves
const pattern = openApi.components.schemas.CreatePerson.properties.displayName.pattern

describe('name pattern of the OpenAPI document', () => {
  it('is present', () => {
    expect(typeof pattern).toBe('string')
    expect(pattern.length).toBeGreaterThan(0)
  })

  it.each([
    [true, 'Ann Smith'],
    [true, 'Zo\u00EB \u00C5ngstr\u00F6m'],
    [true, 'e\u0301'],
    [true, 'A'],
    [true, '\u2764\uFE0F'], // an emoji with a variation selector
    [true, 'a\u200D'], // a joiner after a visible character
    [true, '\u0645\u0647\u062F\u06CC\u200C\u0632\u0627\u062F\u0647'], // Persian name with a zero-width non-joiner
    [true, '\uD83D\uDC69\u200D\uD83D\uDCBB'], // emoji sequence with a zero-width joiner
    [true, '\uD83C\uDFF4\uDB40\uDC67\uDB40\uDC62\uDB40\uDC65\uDB40\uDC6E\uDB40\uDC67\uDB40\uDC7F'], // the flag of England: a base character and tag characters
    [true, '\uD83D\uDE00'], // an emoji outside the BMP
    [false, ''],
    [false, 'Ann\rSmith'],
    [false, 'a\0b'],
    [false, 'a\tb'],
    [false, ' a'],
    [false, 'a '],
    [false, 'a\n'],
    [false, 'a\u202Eb'], // right-to-left override
    [false, 'a\u061Cb'],
    [false, '\u3164'],
    [false, 'a\u0085b'],
    [false, 'a\u00ADb'],
    [false, 'a\u115Fb'],
    [false, 'a\u1160b'],
    [false, 'a\u180Eb'],
    [false, 'a\u200Bb'],
    [false, 'a\u200Eb'],
    [false, 'a\u200Fb'],
    [false, 'a\u2028b'],
    [false, 'a\u2066b'],
    [false, 'a\u3164b'],
    [false, 'a\uFEFFb'],
    [false, 'a\uFFA0b'],
    [false, '\u200D'], // only a joiner
    [false, '\u200C\u200C'],
    [false, '\u200C\u200D'],
    [false, '\uFE0F'], // only a variation selector
    [false, '\u200D \uFE0F'],
    [false, 'a\u034Fb'], // combining grapheme joiner
    [false, 'a\u17B4b'],
    [false, 'a\u17B5b'],
    [false, 'a\u2800b'], // Braille blank
    [false, 'a\uFFF9b'],
    [false, 'a\uFFFAb'],
    [false, 'a\uFFFBb'],
    [false, '\u2800'],
    [false, '\uDB40\uDC67'], // only a tag character
    [false, '\uDB41\uDC00'], // only a character of plane 14 after the first tag block
    [false, '\uDB43\uDFFF'], // the last character of plane 14
    [false, '\u180B'], // only a Mongolian variation selector
    [false, '\u180D\u180F'],
    [false, '\uFFF0'],
    [false, 'a\uFFF8b'],
  ])('is %s for the name %j', (expected, name) => {
    expect(new RegExp(pattern).test(name)).toBe(expected)
  })
})

// the same for the contact detail patterns (rows of EmailAddressTests.RegexAddress_Value_ExpectedResult and PhoneNumberTests.RegexNumber_Value_ExpectedResult)
const addressPattern = openApi.components.schemas.UpdateEmailAddress.properties.address.pattern
const numberPattern = openApi.components.schemas.UpdatePhoneNumber.properties.number.pattern

describe('email address pattern of the OpenAPI document', () => {
  it.each([
    [true, 'a@b'],
    [true, 'ann.smith+tag@example.com'],
    [true, 'zo\u00EB@\u00E5ngstr\u00F6m.example'],
    [false, 'a@b@c'],
    [false, 'a\0@b'],
    [false, ' a@b'],
    [false, 'a@b\n'],
    [false, 'a\u202E@b'], // right-to-left override
    [false, 'a@b\u200B'], // zero-width space
    [false, 'a b@c'],
    [false, '@b'],
    [false, 'a@'],
    [false, 'ab'],
  ])('is %s for the address %j', (expected, address) => {
    expect(new RegExp(addressPattern).test(address)).toBe(expected)
  })
})

describe('phone number pattern of the OpenAPI document', () => {
  it.each([
    [true, '+12'],
    [true, '+31612345678'],
    [true, '+123456789012345'], // 15 digits
    [false, '+0123'],
    [false, '+1'],
    [false, '+1234567890123456'], // 16 digits
    [false, '31612345678'],
    [false, '+316 1234'],
    [false, '+31612345678\n'],
    [false, ''],
  ])('is %s for the number %j', (expected, number) => {
    expect(new RegExp(numberPattern).test(number)).toBe(expected)
  })
})
