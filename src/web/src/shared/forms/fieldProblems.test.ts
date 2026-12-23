import { describe, expect, it } from 'vitest'
import { RegisterUser, UpdateEmailAddress, UpdatePerson } from '../../api-rules'
import { findProblem, nameOf, type FieldRules } from './fieldProblems'

describe('nameOf', () => {
  it.each([
    ['Username', 'a username'],
    ['Email address', 'an email address'],
    ['Item', 'an item'],
    ['Order', 'an order'],
    ['Email address 2', 'email address 2'],
  ])('names the field %s as %s', (label, name) => {
    expect(nameOf(label)).toBe(name)
  })
})

describe('findProblem', () => {
  const username = RegisterUser.username
  const name = UpdatePerson.givenName
  const address = UpdateEmailAddress.address

  it.each<[string, FieldRules, string, string | undefined, boolean, string | undefined]>([
    ['nothing', username, 'ada.l', undefined, false, undefined],
    ['too short', username, 'ada', 'X must have at least 5 characters', false, 'minLength'],
    ['too short before an end that is not complete', username, 'ada.', 'X must have at least 5 characters', false, 'minLength'],
    ['an end that is not complete', username, 'ada.l.', 'X is wrong', false, 'pattern'],
    ['a character that is not allowed', username, 'ada l', 'X is wrong', true, 'pattern'],
    ['a character that is not allowed in a text that is too short', username, 'a b', 'X is wrong', true, 'pattern'],
    ['two dots, which no ending can solve', username, 'ada..', 'X is wrong', true, 'pattern'],
    ['nothing at the most characters', username, 'a'.repeat(100), undefined, false, undefined],
    ['too long', username, 'a'.repeat(101), 'X can have at most 100 characters', true, 'maxLength'],
    ['a wrong character before the length', username, ` ${'a'.repeat(101)}`, 'X is wrong', true, 'pattern'],
    ['an email address that is not complete', address, 'ada', 'X is wrong', false, 'pattern'],
    ['two email addresses', address, 'ada@a,b@c', 'X is wrong', true, 'pattern'],
    ['a hidden character in a name', name, 'A​da', 'X is wrong', true, 'pattern'],
    ['a name with a space in it', name, 'Ada Maria', undefined, false, undefined],
  ])('finds %s', (_, rules, text, expected, isFinal, kind) => {
    const problem = findProblem('X', text, rules, 'is wrong')

    expect(problem?.text).toBe(expected)
    expect(!!problem?.isFinal).toBe(isFinal)
    expect(problem?.kind).toBe(kind)
  })

  // every text of at most 4 of these characters, with every ending of at most 2 of them
  it.each<[string, FieldRules, string[]]>([
    ['username', username, ['a', '.', ' ', 'é']],
    ['name', name, ['a', ' ', '​', '‍']],
    ['address', address, ['a', '@', ' ']],
  ])('only calls a problem of the %s final when no ending solves it', (_, { pattern }, characters) => {
    const texts = (length: number): string[] => (length === 0 ? [''] : texts(length - 1).flatMap((text) => [text, ...characters.map((x) => text + x)]))
    const regExp = new RegExp(pattern!)
    const endings = [...new Set(texts(2))]
    const wrong = [...new Set(texts(4))].filter((text) => text !== '' && !!findProblem('X', text, { pattern })?.isFinal === endings.some((x) => regExp.test(text + x)))

    expect(wrong).toEqual([])
  })
})
