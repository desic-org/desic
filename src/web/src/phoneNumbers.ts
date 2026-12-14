import { parsePhoneNumberFromString } from 'libphonenumber-js/min'

// how a saved number is shown, e.g. "+44 20 7946 0958"; as it is when the package can't read it, or would show another number (e.g. one with a 0 after the prefix)
export function formatPhoneNumber(number: string): string {
  const parsed = parsePhoneNumberFromString(number, { extract: false })
  return parsed?.number === number ? parsed.formatInternational() : number
}
