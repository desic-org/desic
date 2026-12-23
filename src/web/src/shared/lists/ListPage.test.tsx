import { describe, expect, it } from 'vitest'
import { ListPage } from './ListPage'

// the rest is covered by the tests of the lists
describe('ListPage', () => {
  // only checked by npm run build, the elements are never shown
  it('has to know whether the user may see deleted items when the api can return them, and only then', () => {
    const list = { heading: 'Items', name: 'items' }
    expect([
      <ListPage {...list} columns={[]} path="/v1/people" canReadDeleted />,
      // @ts-expect-error it is forgotten
      <ListPage {...list} columns={[]} path="/v1/people" />,
      <ListPage {...list} columns={[]} path="/v1/iso3166-countries" />,
      // @ts-expect-error the api has no deleted items for this list
      <ListPage {...list} columns={[]} path="/v1/iso3166-countries" canReadDeleted />,
    ]).toHaveLength(4)
  })
})
