import { useState } from 'react'

export type MarkKind = 'added' | 'removed'

export interface Marks<Item extends { id: string } = { id: string }> {
  added: readonly Item[]
  removed: readonly Item[]
}

const kinds: readonly MarkKind[] = ['added', 'removed']

// what is marked to be added to and removed from one list of an item, e.g. the roles of a user; nothing of it is saved yet, see useSaveMarks
export function useMarks<Item extends { id: string }>() {
  const [marks, setMarks] = useState<Marks<Item>>({ added: [], removed: [] })
  const change = (getItems: (items: readonly Item[], kind: MarkKind) => readonly Item[]) => setMarks((x) => ({ added: getItems(x.added, 'added'), removed: getItems(x.removed, 'removed') }))

  const mark = (item: Item, kind: MarkKind) =>
    change((items, x) => (x !== kind ? items : items.some(({ id }) => id === item.id) ? items.map((other) => (other.id === item.id ? item : other)) : [...items, item]))

  return {
    ...marks,
    add: (item: Item) => mark(item, 'added'), // one that is already marked is replaced
    clear: () => setMarks({ added: [], removed: [] }),
    count: marks.added.length + marks.removed.length,
    // drops the others, and returns how many are left
    keep: (isKept: (item: Item, kind: MarkKind) => boolean) => {
      change((items, kind) => items.filter((item) => isKept(item, kind)))
      return kinds.flatMap((kind) => marks[kind].filter((item) => isKept(item, kind))).length
    },
    remove: (item: Item) => mark(item, 'removed'),
    undo: (id: string) => change((items) => items.filter((item) => item.id !== id)),
  }
}

export const getMark = (marks: Marks, id: string) => kinds.find((kind) => marks[kind].some((item) => item.id === id))

// one part per kind of change, e.g. "2 roles to add"; name is the one of a single item
export function countMarks(name: string, { added, removed }: Marks): string[] {
  const part = (count: number, verb: string) => (count === 0 ? [] : [`${countOf(count, name)} to ${verb}`])
  return [...part(added.length, 'add'), ...part(removed.length, 'remove')]
}

export const countOf = (count: number, name: string) => `${count} ${name}${count === 1 ? '' : 's'}`

export const maxNames = 5

// e.g. “Support” and “Editors”; a name is always between quotes, because it can contain anything, e.g. a comma
export function quote(names: readonly string[]): string {
  const quoted = names.map((name) => `“${name}”`)
  return [quoted.slice(0, -1).join(', '), ...quoted.slice(-1)].filter(Boolean).join(' and ')
}

// what someone else did, e.g. “Support” was removed, or 6 roles were removed; nothing without items
export function describe(items: readonly { id: string; name?: string }[], name: string, verb: string): string[] {
  if (items.length === 0) return []
  return [`${items.length > maxNames ? countOf(items.length, name) : quote(items.map((x) => x.name ?? x.id))} ${items.length === 1 ? 'was' : 'were'} ${verb}`]
}
