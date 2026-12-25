import type { ListPreference } from '../../api'
import { PanelButton } from '../PanelButton'
import { isColumnShown } from './isColumnShown'
import type { Column } from './Table'

// the button of a list with the panel to choose its columns; a choice is visible and saved right away
export function ColumnsButton<Item, Property extends string>({
  columns,
  name,
  onChange,
  onReset,
  preference,
}: {
  columns: readonly Column<Item, Property>[] // without the ones that are always shown
  name: string // of the items, e.g. people
  onChange: (changes: Pick<ListPreference, 'addedColumns' | 'hiddenColumns'>) => void
  onReset: () => void
  preference: ListPreference
}) {
  // only what differs from the default, so that a column that a later version shows by default also appears for who once hid another one
  // the names of columns that don't exist (anymore) aren't in it, so they are forgotten
  function toggle(column: Column<Item, Property>) {
    const isShown = (x: Column<Item, Property>) => isColumnShown(x, preference) !== (x === column)
    onChange({
      addedColumns: columns.filter((x) => x.isExtra && isShown(x)).map((x) => x.label),
      hiddenColumns: columns.filter((x) => !x.isExtra && !isShown(x)).map((x) => x.label),
    })
  }

  return (
    <PanelButton className="columns-button" icon={<svg viewBox="0 0 16 16" aria-hidden="true"><path d="M2 3h12v10H2zM6 3v10M10 3v10" /></svg>} text="Columns">
      {(id) => (
        <div id={id} role="group" tabIndex={-1} aria-label={`Columns of ${name}`} className="panel columns">
          {columns.map((column) => (
            <label key={column.label}>
              <input type="checkbox" checked={isColumnShown(column, preference)} onChange={() => toggle(column)} /> {column.label}
            </label>
          ))}
          <button onClick={onReset}>Reset columns and page size</button>
        </div>
      )}
    </PanelButton>
  )
}
