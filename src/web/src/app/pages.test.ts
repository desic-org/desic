import { expect, it } from 'vitest'
import source from '../../../Domain/EntityTypes/SystemEntityTypes.cs?raw'
import { pages } from './pages'

// a wrong or forgotten key gives no error: there would just be no link
it('gives the page of every item the key of an entity type that exists in the api, each once', () => {
  const keys = [...source.matchAll(/Key: "(\w+)"/g)].map((x) => x[1])
  const used = pages.filter((page) => page.path.endsWith('/:id') || page.entityType).map((page) => page.entityType)

  expect(keys).toContain('user') // the file is still read as expected
  expect(keys).toEqual(expect.arrayContaining(used))
  expect(new Set(used).size).toBe(used.length)
})
