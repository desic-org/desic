import type { ListPreference } from '../../api'

// whether a list shows a column: as the user chose, or else by default; names in the preference that the list doesn't have are ignored
export function isColumnShown({ isExtra, label }: { isExtra?: boolean; label: string }, { addedColumns, hiddenColumns }: ListPreference) {
  return isExtra ? addedColumns.includes(label) : !hiddenColumns.includes(label)
}
