import { RemoveButton } from './RemoveButton'
import { getMark, type MarkKind, type useMarks } from './useMarks'

// what happens to a row when the marks are saved; the row gets its color from it (index.css)
// text: when it is about something else than the whole row, which then keeps its color
export function Mark({ kind, text }: { kind: MarkKind; text?: string }) {
  return <span className={`mark ${text ? 'partly' : kind}`}>{text ?? `Will be ${kind}`}</span>
}

// the button of a row: the trash can, which only marks it because nothing is saved yet, and "Undo" for a marked one
// name: what the row is, for screen readers, e.g. "role Support"; listId: the heading that gets the focus when the row disappears
// canRemove: false when the user may not change anything (now), then only what is already marked has a button
export function MarkButton<Item extends { id: string }>({ canRemove, disabled, item, listId, marks, name, onChange }: {
  canRemove: boolean
  disabled: boolean
  item: Item
  listId: string
  marks: ReturnType<typeof useMarks<Item>>
  name: string
  onChange: () => void
}) {
  const kind = getMark(marks, item.id)
  if (!kind && !canRemove) return null
  return (
    <RemoveButton
      disabled={disabled}
      isMarked={kind !== undefined}
      label={kind ? `Undo ${name}` : `Remove ${name}`}
      onClick={(event) => {
        if (event.detail > 1) return // the second click of a double click would undo the first one, or the next row
        event.currentTarget.focus() // Safari doesn't do this for a click, and ChangesBar scrolls to what has the focus
        if (kind === 'added') document.getElementById(listId)?.focus()
        if (kind) marks.undo(item.id)
        else marks.remove(item)
        onChange()
      }}
    />
  )
}
