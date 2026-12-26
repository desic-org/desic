// the rules of a text that openapi.json has, see api-rules.ts
export interface FieldRules {
  maxLength?: number
  minLength?: number
  pattern?: string
}

export interface FieldProblem {
  isFinal?: boolean // typing more can't solve it, so it is shown while typing
  kind: string // the text can change while it is the same problem, e.g. with the number of a row
  text: string
}

// the patternText of a name, or of another text of one line: its pattern refuses characters that nobody sees
export const namePatternText = 'has a hidden character, probably copied with the text. Type it again'

// the patternText of a username
export const usernamePatternText = 'can only have letters (a-z), digits, and . _ - between them'

// e.g. "a username", "an email address", "phone number 2"
export function nameOf(label: string): string {
  const name = label.charAt(0).toLowerCase() + label.slice(1)
  return /\d$/.test(name) ? name : `${/^[aeio]/.test(name) ? 'an' : 'a'} ${name}`
}

// a text that isn't complete yet matches the pattern with one of these behind it, if it can still become right; this holds where a letter (or @ and a letter) can follow,
// not for a pattern that ends with digits (a phone number would get its error too soon: readPhoneNumber checks those)
const endings = ['', 'a', '@a']

// what is wrong with a text that isn't empty; only the first problem, and first what typing more can't solve
export function findProblem(label: string, text: string, { maxLength, minLength, pattern }: FieldRules, patternText = "isn't written in the right way"): FieldProblem | undefined {
  const isTooLong = maxLength !== undefined && text.length > maxLength
  const regExp = pattern === undefined ? undefined : new RegExp(pattern)
  const patternProblem = { kind: 'pattern', text: `${label} ${patternText}` }
  if (regExp && !endings.some((ending) => regExp.test(text + ending))) return { ...patternProblem, isFinal: true }
  if (isTooLong) return { isFinal: true, kind: 'maxLength', text: `${label} can have at most ${maxLength} characters` }
  if (minLength !== undefined && text.length < minLength) return { kind: 'minLength', text: `${label} must have at least ${minLength} characters` }
  if (regExp && !regExp.test(text)) return patternProblem
}
