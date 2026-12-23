import { PageHeading } from '../shared/PageHeading'
import type { PageProps } from './pages'

export function Home({ user, hasMenu }: PageProps) {
  return (
    <section>
      <PageHeading>{`Hello ${user.displayName ?? user.username}`}</PageHeading>
      <p>{hasMenu ? 'Choose a page from the menu.' : "You don't have access to any pages yet. Ask an administrator."}</p>
    </section>
  )
}
