// the display name that the form suggests
export function joinNames(givenName?: string | null, familyName?: string | null): string {
  return [givenName?.trim(), familyName?.trim()].filter(Boolean).join(' ')
}

// how a person is called in lists and headings: the display name, else the given and family name, else a placeholder
export function personName(person: { displayName?: string | null; givenName?: string | null; familyName?: string | null }): string {
  return person.displayName ?? (joinNames(person.givenName, person.familyName) || 'Unnamed person')
}
