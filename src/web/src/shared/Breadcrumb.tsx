import { Link } from 'react-router'
import type { PageState } from './forms/useFormPage'

interface Item {
  label: string
  to: string
  state?: PageState
}

// the path above the heading of a page that is below another one, e.g. People › Ada Lovelace › Edit; current is the page itself, without a link
export function Breadcrumb({ items, current }: { items: Item[]; current: string }) {
  return (
    <nav className="breadcrumb" aria-label="Breadcrumb">
      <ol>
        {items.map(({ label, to, state }) => (
          <li key={to}>
            <Link to={to} state={state}>{label}</Link>
          </li>
        ))}
        <li aria-current="page">{current}</li>
      </ol>
    </nav>
  )
}
