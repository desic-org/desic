// how a person is called in lists and headings: the display name, else the given and family name, else a placeholder
export function personName(person: { displayName?: string | null; givenName?: string | null; familyName?: string | null }): string {
  return person.displayName ?? ([person.givenName, person.familyName].filter(Boolean).join(' ') || 'Unnamed person')
}
