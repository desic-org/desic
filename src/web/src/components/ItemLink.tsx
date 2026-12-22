import { use, type ReactNode } from 'react'
import { Link, useLocation } from 'react-router'
import { ItemPages } from '../itemPages'

// a link to the page of an item, for a user who may see it; otherwise, and on that page itself, only the text (or withoutLink)
// it passes no filters along: those in the history state belong to the list of the page that the link is on
export function ItemLink({ children, id, type, withoutLink = children }: { children: ReactNode; id: string; type: string; withoutLink?: ReactNode }) {
  const address = use(ItemPages)(type, id)
  const { pathname } = useLocation()
  if (!address || address === pathname) return withoutLink
  return <Link to={address}>{children}</Link>
}
