import { useRef, type ReactNode } from 'react'
import { focusOrHeading } from '../shared/focusOrHeading'
import { Mark, MarkButton } from '../shared/items/Mark'
import { getMark, type useMarks } from '../shared/items/useMarks'
import { Table, type Column } from '../shared/lists/Table'
import { AddPermission } from './AddPermission'

// the permissions of a role, in which changes are marked: on the page of a role, and in the form for a new one
// what is marked stays, and can be undone, when the user may not change anything (now); the page has to say what to do with the marks
export function RolePermissions({ adding, canChange, children, disabled, marks, onChange, permissions, setAdding }: {
  adding: boolean // whether the field to add a permission is open
  canChange: boolean
  children?: ReactNode // between the heading and the table
  disabled: boolean // while the page is saving
  marks: ReturnType<typeof useMarks>
  onChange?: () => void
  permissions: readonly string[] // that the role already has
  setAdding: (adding: boolean) => void
}) {
  const addButton = useRef<HTMLButtonElement>(null)
  const items = [...marks.added, ...permissions.map((id) => ({ id }))] // first what is new
  const columns: Column<{ id: string }>[] = [{ label: 'Permission', value: ({ id }) => id }]
  if (canChange || marks.count > 0) {
    columns.push({
      isAction: true,
      label: 'Change',
      value: (item) => {
        const kind = getMark(marks, item.id)
        return (
          <span className="change">
            <MarkButton canRemove={canChange} disabled={disabled} item={item} listId="permissions" marks={marks} name={`permission ${item.id}`} onChange={() => onChange?.()} />
            {kind && <Mark kind={kind} />}
          </span>
        )
      },
    })
  }

  return (
    <>
      <div className="page-header">
        <h2 id="permissions" tabIndex={-1}>Permissions</h2>
        {canChange && <button type="button" ref={addButton} aria-expanded={adding} disabled={disabled} onClick={() => setAdding(!adding)}>Add permission</button>}
      </div>
      {children}
      {canChange && adding && (
        <AddPermission
          disabled={disabled}
          given={items.map((x) => x.id)}
          onChoose={(id) => {
            onChange?.()
            marks.add({ id })
          }}
          onClose={() => {
            setAdding(false)
            focusOrHeading(addButton.current)
          }}
        />
      )}
      {items.length === 0 ? <p>None</p> : <Table cards columns={columns} items={items} labelledBy="permissions" />}
    </>
  )
}

