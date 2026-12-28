import type { UserAccess } from '../api'
import { describe, quote } from '../shared/items/useMarks'

// what someone else changed since the access of a user was loaded, one part per kind of change
export function describeAccessChanges(before: UserAccess, after: UserAccess): string[] {
  const without = <Item extends { id: string }>(items: readonly Item[], others: readonly { id: string }[]) => items.filter((item) => !others.some((x) => x.id === item.id))
  const direct = (access: UserAccess) => access.directPermissions.map((id) => ({ id }))
  const kept = after.roles.flatMap((role) => {
    const old = before.roles.find((x) => x.id === role.id)
    return old ? [{ old, role }] : []
  })
  const otherPermissions = kept.filter(({ old, role }) => String([...old.permissions].sort()) !== String([...role.permissions].sort()))
  return [
    ...describe(without(after.roles, before.roles), 'role', 'added'),
    ...describe(without(before.roles, after.roles), 'role', 'removed'),
    ...kept.filter(({ old, role }) => old.name !== role.name).map(({ old, role }) => `${quote([old.name])} is now called ${quote([role.name])}`),
    ...(otherPermissions.length > 0 ? [`the permissions of ${quote(otherPermissions.map(({ role }) => role.name))} have changed`] : []),
    ...describe(without(direct(after), direct(before)), 'direct permission', 'added'),
    ...describe(without(direct(before), direct(after)), 'direct permission', 'removed'),
  ]
}
