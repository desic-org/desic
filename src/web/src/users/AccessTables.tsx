import { Fragment, type ReactNode } from 'react'
import type { UserAccess } from '../api'
import { ItemLink } from '../shared/items/ItemLink'
import { Mark } from '../shared/items/Mark'
import { getMark, type MarkKind, type Marks } from '../shared/items/useMarks'
import { Table, type Column } from '../shared/lists/Table'

export type RoleOfUser = UserAccess['roles'][number]

// where a permission comes from: given directly, or a role
interface Source {
  id: string
  isDirect: boolean
  kind?: MarkKind // when it is marked; otherwise it stays
  name: string
}

interface Permission {
  id: string
  sources: Source[]
}

// what a page adds to one of the tables to change it
interface Changes<Item extends { id: string }> {
  above?: ReactNode // between the heading and the table, e.g. a field to add something
  button?: ReactNode // next to the heading
  getButton?: (item: Item) => ReactNode // of a row; without it nothing can be changed
  marks: Marks<Item> // what isn't saved yet
}

const noMarks = { added: [], removed: [] }

// whether the user gets or loses a permission: not when it also comes from something that stays
const getKind = (sources: Source[]) => (['added', 'removed'] as const).find((kind) => sources.length > 0 && sources.every((x) => x.kind === kind))

// what a user can do and why: their roles, and every permission with where it comes from; without changes there is nothing to change it
// what is marked is shown as it will be after saving, first what is new
export function AccessTables({ access, permissionChanges, roleChanges }: { access: UserAccess; permissionChanges?: Changes<{ id: string }>; roleChanges?: Changes<RoleOfUser> }) {
  const roleMarks = roleChanges?.marks ?? noMarks
  const directMarks = permissionChanges?.marks ?? noMarks
  const roles = [...roleMarks.added, ...access.roles]
  const direct = [...directMarks.added.map((x) => x.id), ...access.directPermissions]

  const newPermissions = [...directMarks.added.map((x) => x.id), ...roleMarks.added.flatMap((x) => x.permissions)].filter((x) => !access.permissions.includes(x))
  const permissions = [...new Set([...newPermissions, ...access.permissions])].map((id): Permission => {
    const fromRoles = roles.filter((x) => x.permissions.includes(id)).map((x): Source => ({ id: x.id, isDirect: false, kind: getMark(roleMarks, x.id), name: x.name }))
    return { id, sources: direct.includes(id) ? [{ id: 'direct', isDirect: true, kind: getMark(directMarks, id), name: '[Direct]' }, ...fromRoles] : fromRoles }
  })

  const roleColumns: Column<RoleOfUser>[] = [{ label: 'Role', value: (role) => <ItemLink type="role" id={role.id}>{role.name}</ItemLink> }]
  const getRoleButton = roleChanges?.getButton
  if (getRoleButton) {
    roleColumns.push({
      isAction: true,
      label: 'Change',
      value: (role) => {
        const kind = getMark(roleMarks, role.id)
        return <span className="change">{getRoleButton(role)}{kind && <Mark kind={kind} />}</span>
      },
    })
  }

  const permissionColumns: Column<Permission>[] = [
    { label: 'Permission', value: ({ id: permission }) => permission },
    { label: 'From', value: ({ sources }) => sources.map((source, i) => <Fragment key={source.id}>{i > 0 && ', '}<From {...source} /></Fragment>) },
  ]
  const getPermissionButton = permissionChanges?.getButton
  if (getPermissionButton) {
    permissionColumns.push({
      isAction: true,
      label: 'Change',
      // only the direct one can be changed here
      value: ({ id, sources }) => {
        const kind = getKind(sources)
        const direct = sources.find((x) => x.isDirect)
        if (!direct && !kind) return null
        return (
          <span className="change">
            {direct && getPermissionButton({ id })}
            {kind ? <Mark kind={kind} /> : direct?.kind && <Mark kind={direct.kind} text={`Direct will be ${direct.kind}`} />}
          </span>
        )
      },
    })
  }

  return (
    <>
      <AccessTable changes={roleChanges} columns={roleColumns} heading="Roles" id="roles" items={roles} />
      <AccessTable changes={permissionChanges} columns={permissionColumns} heading="Permissions" id="permissions" items={permissions} />
    </>
  )
}

// a role can be called "[Direct]" too, so the real one has its own look
function From({ isDirect, kind, name }: Source) {
  const text = isDirect ? <span className="direct">{name}</span> : name
  if (kind === 'added') return <ins>{text}<span className="visually-hidden"> (will be added)</span></ins>
  if (kind === 'removed') return <><del>{text}</del><span className="visually-hidden"> (will be removed)</span></>
  return text
}

function AccessTable<Item extends { id: string }>({ changes, columns, heading, id, items }: { changes?: Pick<Changes<Item>, 'above' | 'button'>; columns: Column<Item>[]; heading: string; id: string; items: Item[] }) {
  return (
    <>
      <div className="page-header">
        <h2 id={id} tabIndex={-1}>{heading}</h2>
        {changes?.button}
      </div>
      {changes?.above}
      {items.length === 0 ? <p>None</p> : <Table cards columns={columns} items={items} labelledBy={id} />}
    </>
  )
}
