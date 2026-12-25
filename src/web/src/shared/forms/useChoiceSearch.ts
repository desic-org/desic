import { useEffect, useState } from 'react'
import { ApiError, getApi, getListUrl, type ListItem, type ListOrderingProperty, type ListPath, type ListPathWithItem, type ListQuery } from '../../api'
import type { Choice } from './choices'
import { listStatus } from './listStatus'

type TextProperty<T> = { [K in keyof T]-?: NonNullable<T[K]> extends string ? (string extends NonNullable<T[K]> ? K : never) : never }[keyof T] & string

// a list of the api to choose an item from by searching while typing, so that the list can have any number of items; another name than the api has doesn't compile
export type ChoiceSearch = {
  [P in ListPath]: {
    filter: TextProperty<ListQuery<P>> // the parameter for the text, e.g. NameContains
    maxLength: number // of the text: the api refuses a longer one
    orderBy: readonly ListOrderingProperty<P>[] // the best matches first
    path: P
    text: TextProperty<ListItem<P>> // the value of an item that is shown, e.g. its name
  }
}[ListPath]

// one that can also show the name of an item of which only the id is known, e.g. in an address
export type ItemSearch = Extract<ChoiceSearch, { path: ListPathWithItem }>

const delay = 250 // ms after the last key

interface Answer {
  data?: { items: { id: string }[]; totalCount?: number | null }
  error?: ApiError
  url: string // what it belongs to
}

// what the api finds for the text, at most count items; nothing is loaded without a text, e.g. while the field is closed
// an answer only counts for the text that it was asked for: from the first key until the next answer there are no choices, but the status "Loading..."
export function useChoiceSearch(search: ChoiceSearch | undefined, count: number, text: string | undefined): { choices: Choice[]; hasMore: boolean; status?: string } {
  const [answer, setAnswer] = useState<Answer>()
  const url = search && text !== undefined ? getListUrl(search.path, { Count: count, IncludeTotalCount: true, OrderBy: [...search.orderBy], [search.filter]: text || undefined }) : undefined

  useEffect(() => {
    if (url === undefined) return
    const controller = new AbortController()
    const timer = setTimeout(
      () => {
        getApi(url, controller.signal).then(
          ({ data }) => {
            if (!controller.signal.aborted) setAnswer({ data, url })
          },
          (error) => {
            if (!controller.signal.aborted) setAnswer({ error: error instanceof ApiError ? error : new ApiError(0, { title: String(error) }), url })
          },
        )
      },
      text ? delay : 0,
    )
    return () => {
      clearTimeout(timer)
      controller.abort()
      setAnswer(undefined) // opening the field again asks the api again
    }
  }, [text, url])

  if (!search) return { choices: [], hasMore: false }
  const current = answer?.url === url ? answer : undefined
  const items = current?.data?.items ?? []
  return {
    choices: items.map((item) => ({ text: String((item as Record<string, unknown>)[search.text]), value: item.id })),
    hasMore: (current?.data?.totalCount ?? 0) > items.length,
    status: listStatus(current ?? {}),
  }
}
