import { createContext } from 'react'

// the address of the page of an item, by the key of its entity type (type.key in the api) and its id; undefined when the type has no page, or the user may not see it
// filled by Layout from pages.tsx; without it nothing is a link
export const ItemPages = createContext<(type: string, id: string) => string | undefined>(() => undefined)
