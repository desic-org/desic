import { useState } from 'react'
import { ApiError } from '../../api'
import type { useApi } from '../useApi'

type Loaded<Data> = Pick<ReturnType<typeof useApi<Data>>, 'data' | 'error' | 'etag' | 'reload'>

interface Options<Data> {
  // what has to be right before anything is saved, e.g. that a role still has the permissions that the page shows; returns why nothing is saved, after it has changed the marks
  check?: () => Promise<string | undefined>
  clear: () => void // drops all marks
  // what is different, after dropping the marks that someone else already did; left: how many marks there still are
  compare: (before: Data, after: Data) => { changes: string[]; left: number }
  count: number // of all marks on the page
  getName: (data: Data) => string // of the item itself
  isDeleted?: (data: Data) => boolean // when the page can also show a deleted item
  loaded: Loaded<Data> // the item that the marks are about
  onSaved: () => void
  send: (etag: string) => Promise<void>
}

export type Outcome = 'saved' | { error: ApiError } | { message: string }

const lost = 'Nothing was saved, and your changes are gone:'
const checkAgain = 'Check your changes and save again.'

// saves everything that is marked on a page together, or nothing of it, and only when the item is still as the page shows it
// every load that brings something else while there are marks says what changed, whatever the reason for loading was; after that message, saving works again
// while it is busy nothing may be marked: it would be lost, or saved without having been seen
export function useSaveMarks<Data extends object>({ check, clear, compare, count, getName, isDeleted, loaded, onSaved, send }: Options<Data>) {
  const { data, error, etag, reload } = loaded
  const [seen, setSeen] = useState<{ data: Data; etag?: string }>() // what the marks are based on
  const [isRefused, setIsRefused] = useState(false) // whether the api said that something changed, and that isn't loaded yet
  const [isSaving, setIsSaving] = useState(false)
  const [isLoading, setIsLoading] = useState(false) // whether the page still shows what was there before saving
  const [outcome, setOutcome] = useState<Outcome>()

  if (data && data !== seen?.data) {
    setSeen({ data, etag })
    setIsLoading(false)
    setIsRefused(false)
    if (seen && count > 0) reconcile(seen.data, data, isRefused || etag !== seen.etag)
  }
  if (error?.status === 404 && seen && count > 0) drop(`${lost} “${getName(seen.data)}” was deleted.`)

  function drop(message: string) {
    clear()
    setOutcome({ message })
  }

  function reconcile(before: Data, after: Data, hasChanged: boolean) {
    const [oldName, newName] = [getName(before), getName(after)]
    if (isDeleted?.(after)) drop(`${lost} “${oldName}” was deleted.`)
    // the changes were meant for what had this name; by exchanging names someone could make others give more access than they mean to
    else if (oldName !== newName) drop(`${lost} “${oldName}” is now called “${newName}”.`)
    else if (hasChanged) {
      const { changes, left } = compare(before, after)
      const text = changes.join(', ')
      if (left === 0) setOutcome({ message: `Someone else already did this. Changed in the meantime: ${text}.` })
      else if (changes.length === 0) setOutcome({ message: `Something was changed and changed back since you opened this page. ${checkAgain}` })
      else setOutcome({ message: `Someone else changed this in the meantime: ${text}. ${checkAgain}` })
    }
  }

  function loadAgain() {
    setIsLoading(true)
    reload()
  }

  async function save() {
    if (etag === undefined) return
    setIsSaving(true)
    setOutcome(undefined)
    try {
      const message = await check?.()
      if (message) setOutcome({ message })
      else await sendAll(etag)
    } catch (error) {
      if (!(error instanceof ApiError)) throw error
      setOutcome({ error })
    }
    setIsSaving(false)
  }

  async function sendAll(etag: string) {
    try {
      await send(etag)
    } catch (error) {
      // it was changed or deleted, and loading it again says how
      if (!(error instanceof ApiError) || (error.status !== 412 && error.status !== 404)) throw error
      setIsRefused(true)
      loadAgain()
      return
    }
    clear()
    setOutcome('saved')
    loadAgain()
    onSaved()
  }

  return {
    canSave: etag !== undefined,
    isBusy: isSaving || (isLoading && !error),
    outcome,
    save,
    setOutcome, // undefined when the user goes on, so that a message about an earlier attempt doesn't stay
  }
}
