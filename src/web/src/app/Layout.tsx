import { useEffect, useRef } from 'react'
import { generatePath, matchPath, NavLink, Route, Routes, useLocation } from 'react-router'
import { ItemPages } from '../shared/items/itemPages'
import { PageHeading } from '../shared/PageHeading'
import { useSystemMode, withoutChanges } from '../shared/systemMode'
import { ErrorBoundary } from './ErrorBoundary'
import { pages, type PageProps } from './pages'

// the menu and the page of the current address
export function Layout(props: Omit<PageProps, 'hasMenu'>) {
  // only for what a page shows; which pages someone may open doesn't change, otherwise an open form would disappear, with what was typed
  const pageUser = useSystemMode() === 'ReadOnly' ? withoutChanges(props.user) : props.user
  const { pathname } = useLocation()
  const content = useRef<HTMLDivElement>(null)
  const getMissing = (permissions: string[] = []) => permissions.filter((permission) => !props.user.permissions.includes(permission))
  const menu = pages.filter((page) => page.menuLabel && getMissing(page.permissions).length === 0)

  function getItemPage(type: string, id: string) {
    const page = pages.find((x) => x.entityType === type)
    return page && getMissing(page.permissions).length === 0 ? generatePath(page.path, { id }) : undefined
  }

  const missing = getMissing(pages.find(({ path }) => matchPath(path, pathname))?.permissions)
  const page = `${pathname} ${missing.length > 0}` // also changes when the page becomes "No access", because the user took a permission away from themselves
  const shownPage = useRef(page)

  // the browser does this itself when it loads a page, but not when only the content changes
  useEffect(() => {
    if (shownPage.current === page) return
    shownPage.current = page
    content.current?.querySelector('h1')?.focus()
  }, [page])

  return (
    <div className="layout">
      {menu.length > 0 && (
        <nav className="menu" aria-label="Main">
          <ul>
            {menu.map(({ path, menuLabel }) => (
              <li key={path}>
                <NavLink to={path}>{menuLabel}</NavLink>
              </li>
            ))}
          </ul>
        </nav>
      )}
      <div className="content" ref={content}>
        {/* the key starts every page anew, also after an error and for another item of the same page */}
        <ErrorBoundary key={pathname}>
          <ItemPages value={getItemPage}>
            <Routes>
              {pages.map(({ path, Component, permissions }) => {
                const missing = getMissing(permissions)
                return <Route key={path} path={path} element={missing.length > 0 ? <PermissionsRequired missing={missing} /> : <Component {...props} user={pageUser} hasMenu={menu.length > 0} />} />
              })}
              <Route path="*" element={<NotFound />} />
            </Routes>
          </ItemPages>
        </ErrorBoundary>
      </div>
    </div>
  )
}

function PermissionsRequired({ missing }: { missing: string[] }) {
  const names = [missing.slice(0, -1).join(', '), ...missing.slice(-1)].filter(Boolean).join(' and ') // e.g. a, b and c
  return (
    <section>
      <PageHeading>No access</PageHeading>
      <p>You need the {missing.length > 1 ? 'permissions' : 'permission'} {names} to see this page. Ask an administrator.</p>
    </section>
  )
}

function NotFound() {
  return (
    <section>
      <PageHeading>Page not found</PageHeading>
      <p>There is nothing at this address.</p>
    </section>
  )
}
