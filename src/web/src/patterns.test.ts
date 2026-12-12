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
    [true, '\u0645\u0647\u062F\u06CC\u200C\u0632\u0627\u062F\u0647'], // Persian name with a zero-width non-joiner
    [true, '\uD83D\uDC69\u200D\uD83D\uDCBB'], // emoji sequence with a zero-width joiner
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
  ])('is %s for the name %j', (expected, name) => {
    expect(new RegExp(pattern).test(name)).toBe(expected)
  })
})
