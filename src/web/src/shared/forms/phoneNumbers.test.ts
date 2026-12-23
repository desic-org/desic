import { getCountries, getExampleNumber } from 'libphonenumber-js/min'
import examples from 'libphonenumber-js/mobile/examples'
import { describe, expect, it } from 'vitest'
import { searchChoices } from './choices'
import { chooseCountry, countryChoices, findCountryOfTimeZone, formatPhoneNumber, getPhoneInput, isSameNumber, leavePhoneNumber, readPhoneNumber, typePhoneNumber, type PhoneInput } from './phoneNumbers'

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

describe('getPhoneInput', () => {
  it.each([
    ['+442079460958', undefined, 'GB', '020 7946 0958'],
    ['+390612345678', undefined, 'IT', '06 1234 5678'],
    ['+14163922489', undefined, 'CA', '(416) 392-2489'],
    ['+15550199999', undefined, 'US', '(555) 019-9999'], // the code is shared, and the number doesn't say which country it is
    ['+15550199999', 'CA', 'CA', '(555) 019-9999'],
    ['+15550199999', 'NL', 'US', '(555) 019-9999'], // a country with another code can't be right
    ['+80012345678', undefined, '', '+800 1234 5678'],
    ['+999123456', undefined, '', '+999123456'],
    ['+4402079460958', undefined, '', '+4402079460958'],
  ])('gives the fields for %s (chosen: %s)', (number, chosen, country, text) => {
    expect(getPhoneInput(number, chosen)).toEqual({ country, text })
  })
})

describe('typePhoneNumber', () => {
  it.each<[string, PhoneInput, PhoneInput]>([
    ['formats', { country: 'GB', text: '02079460958' }, { country: 'GB', text: '020 7946 0958' }],
    ['switches the country at +', { country: 'GB', text: '+33612345678' }, { country: 'FR', text: '+33 6 12 34 56 78' }],
    ['switches between countries with the same code', { country: 'US', text: '+14163922489' }, { country: 'CA', text: '+1 416 392 2489' }],
    ['keeps a country with the same code', { country: 'CA', text: '+1555' }, { country: 'CA', text: '+1 555' }],
    ['keeps the country while the code is incomplete', { country: 'NL', text: '+4' }, { country: 'NL', text: '+4' }],
    ['has no country for +800', { country: 'NL', text: '+80012345678' }, { country: '', text: '+800 1234 5678' }],
    ['reads an international number in brackets', { country: 'NL', text: ' (+44) 20 7946 0958' }, { country: 'GB', text: '+44 20 7946 0958' }],
    ['reads the thin spaces that French texts have', { country: 'FR', text: '06\u202F12\u202F34\u202F56\u202F78' }, { country: 'FR', text: '06 12 34 56 78' }],
    ['reads full-width characters', { country: 'NL', text: '\uFF0B\uFF14\uFF1420\u30007946\u30000958' }, { country: 'GB', text: '+44 20 7946 0958' }],
    ['reads Arabic digits', { country: 'EG', text: '\u0660\u0661\u0660\u0661\u0662\u0663\u0664\u0665\u0666\u0667\u0668' }, { country: 'EG', text: '010 12345678' }],
    ['keeps digits that the package fails at', { country: 'CV', text: '09' }, { country: 'CV', text: '09' }],
    ['removes invisible characters', { country: 'NL', text: '\u202A+442079460958\u202C' }, { country: 'GB', text: '+44 20 7946 0958' }],
    ['leaves other text as it is', { country: 'GB', text: '02079460958 ext 12' }, { country: 'GB', text: '02079460958 ext 12' }],
    ['leaves two numbers as they are', { country: 'GB', text: '02079460958 | 02079460959' }, { country: 'GB', text: '02079460958 | 02079460959' }],
    ['leaves a bracket as it is', { country: 'US', text: '(' }, { country: 'US', text: '(' }],
  ])('%s', (_, input, expected) => {
    expect(typePhoneNumber(input, true)).toEqual(expected)
  })

  it('leaves the text as it is when it must not be formatted, but does switch the country', () => {
    expect(typePhoneNumber({ country: 'GB', text: '+3361234' }, false)).toEqual({ country: 'FR', text: '+3361234' })
  })

  it.each<[string, PhoneInput, string]>([
    ['the saved number again', { country: 'US', text: '+1 2 ' }, ''],
    ['another number', { country: '', text: '+123' }, 'US'],
  ])('has the right country for %s, when the saved one has none', (_, input, country) => {
    expect(typePhoneNumber(input, false, { country: '', text: '+12' })).toEqual({ ...input, country })
  })
})

describe('leavePhoneNumber', () => {
  it.each<[string, PhoneInput, PhoneInput]>([
    ['shows a complete number as in its country', { country: 'GB', text: '+44 20 7946 0958' }, { country: 'GB', text: '020 7946 0958' }],
    ['formats what was changed in the middle', { country: 'GB', text: '020 71 46 0958' }, { country: 'GB', text: '020 7146 0958' }],
    ["keeps one that can't be right as it was typed", { country: 'GB', text: '020 7946' }, { country: 'GB', text: '020 7946' }],
  ])('%s', (_, input, expected) => {
    expect(leavePhoneNumber(input)).toEqual(expected)
  })
})

describe('chooseCountry', () => {
  it.each<[string, PhoneInput, string, PhoneInput]>([
    ['keeps the digits', { country: 'GB', text: '0612345678' }, 'FR', { country: 'FR', text: '06 12 34 56 78' }],
    ['replaces the code after +', { country: '', text: '+44 612345678' }, 'FR', { country: 'FR', text: '06 12 34 56 78' }],
    ['formats a number that was typed without a country', { country: '', text: '0612345678' }, 'NL', { country: 'NL', text: '06 12345678' }],
    ["replaces the country's own code after 00", { country: 'NL', text: '0031612345678' }, 'FR', { country: 'FR', text: '06 12 34 56 78' }],
    ['keeps the 0 as part of the number, also where a 0 is for calling abroad', { country: 'CV', text: '0501234567' }, 'AE', { country: 'AE', text: '050 123 4567' }],
    ['keeps digits that are for calling abroad in the first country', { country: 'SG', text: '01512 3456789' }, 'DE', { country: 'DE', text: '01512 3456789' }],
    ['keeps them also when they are shorter', { country: 'SG', text: '012-345 6789' }, 'MY', { country: 'MY', text: '012-345 6789' }],
    ['replaces the code after 00', { country: 'NL', text: '0044 612345678' }, 'FR', { country: 'FR', text: '06 12 34 56 78' }],
    ['shows the complete number without a country', { country: 'GB', text: '020 7946 0958' }, '', { country: '', text: '+44 20 7946 0958' }],
    ['keeps an extension, so that saving can refuse it', { country: '', text: '+44 20 7946 0958 ext. 12' }, 'GB', { country: 'GB', text: '+44 20 7946 0958 ext. 12' }],
    ['keeps a complete number without a country as it is', { country: '', text: '+4402079460958' }, '', { country: '', text: '+4402079460958' }],
    ['accepts no number yet', { country: '', text: '' }, 'NL', { country: 'NL', text: '' }],
  ])('%s', (_, input, country, expected) => {
    expect(chooseCountry(input, country)).toEqual(expected)
  })
})

describe('readPhoneNumber', () => {
  it.each([
    ['GB', '020 7946 0958', '+442079460958'],
    ['GB', '2079460958', '+442079460958'], // without the 0
    ['GB', '+44 (0)20 7946 0958', '+442079460958'],
    ['NL', '0044 20 7946 0958', '+442079460958'],
    ['', '+80012345678', '+80012345678'],
    ['US', '(555) 019-9999', '+15550199999'], // the right length, but not an existing number
    ['IT', '06 1234 5678', '+390612345678'], // the 0 belongs to the number
    ['CI', '0712345678', '+2250712345678'],
  ])('reads %s %s as %s', (country, text, number) => {
    expect(readPhoneNumber({ country, text })).toEqual({ number })
  })

  it.each([
    ['GB', '020 7946', 'Phone number is too short for United Kingdom'],
    ['FR', '06 12 34 56 7', 'Phone number is too short for France'], // the package accepts it, with the 0
    ['US', '06 1234 5678', 'Phone number is too short for United States'], // a Dutch number
    ['US', '1 202 555 012', 'Phone number is too short for United States'],
    ['GB', '020 7946 0958 999', 'Phone number is too long for United Kingdom'],
    ['DE', '030 123456789012', 'Phone number is too long for Germany'], // possible in Germany, but too long for the api
    ['', '0612345678', 'Choose a country for a phone number, or start it with + and the country code'],
    ['GB', '+999 123456', 'Phone number has a code after the + that no country has'],
    ['GB', '+210 1234', 'Phone number has a code after the + that no country has'], // +212 is Morocco
    ['GB', '+999', 'Phone number has a code after the + that no country has'],
    ['GB', '00 35', 'Phone number has a code after the + that no country has'], // 00 358 is Finland
    ['US', '011 3', 'Phone number has a code after the + that no country has'], // 011 353 is Ireland
    ['GB', '020 7946 0958 ext. 12', 'Phone number can only have digits, without an extension or other text'],
    ['GB', '020 7946 0958#12', 'Phone number can only have digits, without an extension or other text'],
    ['GB', '020 7946 0958 | 020 7946 0959', 'Phone number can only have digits, without an extension or other text'],
    ['DE', '030 123456 ~12', 'Phone number can only have digits, without an extension or other text'], // the package would add the 12
    ['IN', '091234567\u096E\u096F', 'Phone number can only have digits, without an extension or other text'], // Devanagari digits, which the package would leave out
    ['LT', '0860456689', "Phone number isn't a possible number for Lithuania"], // the package would leave out the 8 when it reads the result
    ['GB', 'hello', 'Phone number can only have digits, without an extension or other text'],
    ['GB', '+', "Phone number isn't a possible number"],
    ['GB', '9'.repeat(100_000), 'Phone number is too long'],
  ])('refuses %s %s', (country, text, error) => {
    const result = readPhoneNumber({ country, text })

    expect(result).toMatchObject({ problem: { text: error } })
    expect('problem' in result && result.problem.isFinal).toBe(/too long|only have digits/.test(error) || /^\+\d/.test(text)) // more digits don't solve it
  })

  it('names the field', () => {
    expect(readPhoneNumber({ country: '', text: '06' }, 'Phone number 2')).toMatchObject({ problem: { text: 'Choose a country for phone number 2, or start it with + and the country code' } })
  })

  it('never calls a number too long while a right one is typed', () => {
    const tooLong = getCountries().flatMap((country) => {
      const example = getExampleNumber(country, examples)!
      const texts = [example.formatNational(), example.number, example.formatInternational()]
      return texts.flatMap((text) => Array.from(text, (_, i) => text.slice(0, i + 1))).filter((text) => {
        const result = readPhoneNumber({ country, text })
        return 'problem' in result && result.problem.isFinal
      })
    })
    expect(tooLong).toEqual([])
  })

  it('accepts the example number of every country', () => {
    const refused = getCountries().filter((country) => {
      const example = getExampleNumber(country, examples)!
      const result = readPhoneNumber({ country, text: example.formatNational() })
      return !('number' in result) || result.number !== example.number
    })
    expect(refused).toEqual([])
  })
})

describe('isSameNumber', () => {
  it.each<[string, PhoneInput, PhoneInput, boolean]>([
    ['spaces', { country: 'FR', text: '06 123 4567' }, { country: 'FR', text: '061234567' }, true],
    ['another digit', { country: 'FR', text: '061234568' }, { country: 'FR', text: '061234567' }, false],
    ['another country', { country: 'GG', text: '020 7946 0958' }, { country: 'GB', text: '020 7946 0958' }, false],
    ['an extension', { country: 'GB', text: '020 7946 0958 ext.' }, { country: 'GB', text: '020 7946 0958' }, false],
    ['nothing, for a saved text that is no number', { country: '', text: 'x' }, { country: '', text: 'x' }, true],
  ])('compares with %s', (_, input, saved, expected) => {
    expect(isSameNumber(input, saved)).toBe(expected)
  })
})

describe('findCountryOfTimeZone', () => {
  const timeZones = [{ countryAlpha2: 'aq', name: 'Antarctica/Troll' }, { countryAlpha2: 'in', name: 'Asia/Kolkata' }, { countryAlpha2: 'nl', name: 'Europe/Amsterdam' }, { name: 'UTC' }]

  it.each([
    ['Europe/Amsterdam', 'NL'],
    ['Asia/Calcutta', 'IN'], // the old name, which Chromium reports
    ['UTC', ''],
    ['Antarctica/Troll', ''], // without phone numbers of its own
    ['Europe/Nowhere', ''],
  ])('finds the one of %s', (timeZone, country) => {
    expect(findCountryOfTimeZone(timeZones, timeZone)).toBe(country)
  })
})

describe('countryChoices', () => {
  it.each([
    ['+44', ['GB', 'GG', 'IM', 'JE']],
    ['nether', ['NL', 'BQ']], // the one that starts with it first
    ['uk', ['GB', 'UA']],
    ['turkey', ['TR']],
  ])('finds %s', (text, countries) => {
    const found = searchChoices(countryChoices, text).map((x) => x.value)
    expect(text === '+44' ? found.sort() : found).toEqual(countries)
  })

  it('has the name of every country', () => {
    expect(countryChoices).toHaveLength(getCountries().length)
    expect(countryChoices.filter((x) => x.text.startsWith(`${x.value} `))).toEqual([])
  })
})
