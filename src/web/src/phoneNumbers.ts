import { AsYouType, getCountries, getCountryCallingCode, isSupportedCountry, parsePhoneNumberFromString, validatePhoneNumberLength, type CountryCode, type PhoneNumber } from 'libphonenumber-js/min'
import { canonicalTimeZone, type Choice, type TimeZone } from './choices'
import { nameOf, type FieldProblem } from './fieldProblems'

// what is shown in the two fields of a phone number: a country (its ISO 3166 code, empty for none) and the number as people in that country write it, or the complete number with "+"
export interface PhoneInput {
  country: string
  text: string
}

// the fields of a saved number, and the number as it was saved
export interface SavedPhone extends PhoneInput {
  number: string
}

const maxLength = 16 // PhoneNumber.MaxLengthNumber in src/Domain: the "+" and 15 digits; some countries have numbers that are longer, which the api refuses

// the country that a shared prefix is shown as when the number doesn't say which one it is; it only decides what is shown, since the prefix is the same
const mainCountries: Record<string, CountryCode> = { 1: 'US', 7: 'RU', 39: 'IT', 44: 'GB', 47: 'NO', 61: 'AU', 212: 'MA', 262: 'RE', 290: 'SH', 358: 'FI', 590: 'GP', 599: 'CW' }

const countryNames = new Intl.DisplayNames('en', { type: 'region' })
const countryName = (country: string) => countryNames.of(country) ?? country
const asCountry = (country: string) => (isSupportedCountry(country) ? country : undefined)

// names that people search for, but that the browser doesn't use or that find another country first
const otherNames: Partial<Record<string, string>> = { AE: 'UAE', CZ: 'Czech Republic', GB: 'UK', TR: 'Turkey', US: 'USA' }

// the countries with their calling code, which the search of ChoiceField also finds
export const countryChoices: readonly Choice[] = getCountries()
  .map((country) => ({ otherNames: otherNames[country], text: `${countryName(country)} (+${getCountryCallingCode(country)})`, value: country }))
  .sort((a, b) => a.text.localeCompare(b.text, 'en'))

// the "+" and the digits of a text; undefined if it has anything else than a number, which the package would leave out, sometimes with the digits behind it
// copied numbers can have invisible characters, and spaces, signs and digits that the package doesn't always read
function getDigits(text: string): string | undefined {
  const simple = text
    .replace(/\p{Cf}/gu, '') // invisible
    .replace(/[\uFF01-\uFF5E]/g, (x) => String.fromCharCode(x.charCodeAt(0) - 0xfee0)) // full-width, e.g. from Japanese
    .replace(/[\u0660-\u0669\u06F0-\u06F9]/g, (x) => String(x.charCodeAt(0) & 15)) // Arabic and Persian digits
  const digits = simple.replace(/[\s()[\]./\-\u2010-\u2015\u2212]/g, '') // spaces, brackets, dots, slashes and dashes
  return /^\+?\d*$/.test(digits) ? digits : undefined
}

function parse(text: string, country = '') {
  const digits = getDigits(text)
  return digits === undefined ? undefined : parsePhoneNumberFromString(digits, { defaultCountry: asCountry(country), extract: false })
}

// how a saved number is shown, e.g. "+44 20 7946 0958"; as it is when the package can't read it, or would show another number (e.g. one with a 0 after the prefix)
export function formatPhoneNumber(number: string): string {
  const parsed = parse(number)
  return parsed?.number === number ? parsed.formatInternational() : number
}

// the country of a complete number; several countries can share a prefix, then the chosen one is kept if it can be right
function findCountry(number: { country?: string; countryCallingCode: string }, chosen = ''): string {
  if (number.country) return number.country
  const sameCode = (country: CountryCode) => getCountryCallingCode(country) === number.countryCallingCode
  const current = asCountry(chosen)
  if (current && sameCode(current)) return current
  return mainCountries[number.countryCallingCode] ?? getCountries().find(sameCode) ?? ''
}

// the fields for a saved number, or after leaving the field; a number that would change is shown complete
export function getPhoneInput(number: string, chosen?: string): PhoneInput {
  const parsed = parse(number)
  if (!parsed) return { country: '', text: number }
  const country = findCountry(parsed, chosen)
  const text = parsed.formatNational()
  return country && parse(text, country)?.number === number ? { country, text } : { country: '', text: formatPhoneNumber(number) }
}

// whether the fields still have the saved number; spaces and punctuation don't matter, since deleting what was typed doesn't put them back
export function isSameNumber(input: PhoneInput, saved: PhoneInput): boolean {
  const digits = getDigits(input.text)
  return input.country === saved.country && (input.text === saved.text || (digits !== undefined && digits === getDigits(saved.text)))
}

// the fields while typing: "+" and a country code choose the country, except for the saved number, which can be shown without one; other text than a number stays as it is, so that saving can refuse it
export function typePhoneNumber({ country, text }: PhoneInput, format: boolean, saved?: PhoneInput): PhoneInput {
  const digits = getDigits(text)
  if (!digits) return { country, text }
  const typing = new AsYouType(asCountry(country))
  let formatted = ''
  try {
    formatted = typing.input(digits)
  } catch {
    // a mistake in the package, e.g. for "09" in Cape Verde and Samoa
  }
  const callingCode = typing.getCallingCode()
  const found = callingCode ? findCountry({ country: typing.getCountry(), countryCallingCode: callingCode }, country) : country
  const complete = saved && digits === getDigits(saved.text) ? saved.country : found
  return {
    country: digits.startsWith('+') ? complete : country,
    text: format && getDigits(formatted) === digits ? formatted : text,
  }
}

// the fields after leaving the field with the number; one that can't be right stays as it was typed
export function leavePhoneNumber(input: PhoneInput): PhoneInput {
  const result = readPhoneNumber(input)
  return 'number' in result ? getPhoneInput(result.number, input.country) : { ...input, text: input.text.trim() }
}

// the fields after choosing another country: the digits stay, the prefix changes
export function chooseCountry(input: PhoneInput, country: string): PhoneInput {
  const digits = getDigits(input.text) ?? ''
  const parsed = parse(digits, input.country)
  if (!parsed) return leavePhoneNumber({ country, text: input.text }) // typed without a country, or not a number
  const hasPlus = digits.startsWith('+')
  if (!country) return { country, text: hasPlus ? input.text : parsed.formatInternational() }
  const isComplete = hasPlus || digits.startsWith('00') // the other prefixes for calling abroad are also how national numbers start, e.g. 015 in Singapore and Germany
  return leavePhoneNumber({ country, text: isComplete ? parsed.nationalNumber : input.text })
}

// why the number can't be right, by its length: which numbers exist changes too often to check that
// without enough digits the package keeps the 0 that people only dial within a country, e.g. +33061234567 for 06 12 34 56 7, so the length is checked without it, except where numbers really start with a 0
// (isValid isn't used for anything else); numbers with +1 never start with 0 or 1
function findProblem(parsed: PhoneNumber) {
  const { countryCallingCode, nationalNumber } = parsed
  const extra = countryCallingCode === '1' ? /^[01]/ : /^0/
  if (!extra.test(nationalNumber) || parsed.isValid()) return validatePhoneNumberLength(parsed.number)
  return validatePhoneNumberLength(`+${countryCallingCode}${nationalNumber.slice(1)}`) ?? 'NOT_A_NUMBER'
}

// what the api needs, or why the number can't be right; the label is the one of the field, for the text
export function readPhoneNumber({ country, text }: PhoneInput, label = 'Phone number'): { number: string } | { problem: FieldProblem } {
  const refuse = (kind: string, text: string, isFinal = false) => ({ problem: { isFinal, kind, text } })
  const digits = getDigits(text)
  if (digits === undefined) return refuse('TEXT', `${label} can only have digits, without an extension or other text`, true)
  const parsed = parse(text, country)
  if (!parsed && !country && !digits.startsWith('+')) return refuse('NO_COUNTRY', `Choose a country for ${nameOf(label)}, or start it with + and the country code`)
  const problem = parsed ? findProblem(parsed) : validatePhoneNumberLength(digits, asCountry(country))
  if (problem === 'INVALID_COUNTRY') return refuse('INVALID_COUNTRY', `${label} has a code after the + that no country has`, digits.startsWith('+')) // after a +, the package only says so once the 3 digits of the longest code don't match; not after 00 and other prefixes for calling abroad, which more digits can make right
  const where = parsed && findCountry(parsed, country)
  const of = where ? ` for ${countryName(where)}` : ''
  if (problem === 'TOO_SHORT') return refuse('TOO_SHORT', `${label} is too short${of}`)
  if (problem === 'TOO_LONG' || (parsed && parsed.number.length > maxLength)) return refuse('TOO_LONG', `${label} is too long${of}`, true)
  // the last check: the package leaves out digits of a few unusual numbers again when it reads its own result, e.g. 0860456689 in Lithuania, which would then be saved as another number than is shown
  if (problem || !parsed || parse(parsed.number)?.number !== parsed.number) return refuse('NOT_A_NUMBER', `${label} isn't a possible number${of}`)
  return { number: parsed.number }
}

// a saved number is sent as it was saved until it is changed, and one that can't be right as it is written
export function getSentNumber(input: PhoneInput, saved?: SavedPhone): string {
  if (saved && isSameNumber(input, saved)) return saved.number
  const result = readPhoneNumber(input)
  return 'number' in result ? result.number : input.text.trim()
}

// the country of a time zone, for a new number; empty when it has none, e.g. UTC
export function findCountryOfTimeZone(timeZones: readonly TimeZone[], timeZone: string): string {
  const canonical = (name: string) => {
    try {
      return canonicalTimeZone(name)
    } catch {
      return name // a name that the browser doesn't know
    }
  }
  const saved = canonical(timeZone)
  const match = timeZones.find((x) => x.name === timeZone) ?? timeZones.find((x) => canonical(x.name) === saved)
  return asCountry(match?.countryAlpha2?.toUpperCase() ?? '') ?? ''
}
