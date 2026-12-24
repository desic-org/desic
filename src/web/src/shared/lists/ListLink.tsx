import type { ReactNode } from 'react'
import { Link, useLocation } from 'react-router'
import type { PageState } from '../forms/useFormPage'

// a link from a list to another page, which passes the filters, order, page size and page of the list along, so that the page can return to it as it was
// fromParent: the page is a form that returns to the list by a step back
export function ListLink({ children, className, fromParent, to }: { children: ReactNode; className?: string; fromParent?: true; to: string }) {
  const { search } = useLocation()
  const state: PageState = { listSearch: search, fromParent }
  return (
    <Link to={to} state={state} className={className}>
      {children}
    </Link>
  )
}
