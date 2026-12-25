import { useLayoutEffect, useRef, useState, type ReactNode } from 'react'
import { ApiError, deleteApi, saveApi, type Appearance, type ListPreference, type UserPreferences } from '../../api'
import { ErrorMessage } from '../ErrorMessage'
import { defaultAppearance, showAppearance, toKnownAppearance } from './appearance'
import { noListPreference, Preferences } from './preferences'

interface Chosen {
  appearance: Appearance
  lists: UserPreferences['lists']
}

type Key = 'appearance' | `lists/${string}` // what is saved with one request, by the last part of its address
const keyOf = (list: string): Key => `lists/${list}`

// saved: what the api has when the user is loaded; after that only this component changes it
// a choice is visible at once and saved in the background; when that fails it stays visible, with a message above the page
export function PreferencesProvider({ children, saved }: { children: ReactNode; saved: UserPreferences }) {
  const [chosen, setChosen] = useState<Chosen>(() => ({ appearance: toKnownAppearance(saved.appearance ?? defaultAppearance), lists: saved.lists }))
  const [failed, setFailed] = useState<ReadonlyMap<Key, ApiError>>(new Map())
  const current = useRef(chosen) // the same as chosen, for a request that is sent later
  const waiting = useRef(new Set<Key>()) // what still has to be sent
  const lastRequest = useRef(Promise.resolve())
  const { appearance, lists } = chosen
  useLayoutEffect(() => showAppearance(appearance), [appearance])

  function show(changes: Partial<Chosen>) {
    current.current = { ...current.current, ...changes }
    setChosen(current.current)
  }

  // one request at a time: otherwise an older choice could arrive last, and replace the newer one
  function enqueue(request: () => Promise<void>) {
    const result = lastRequest.current.then(request)
    lastRequest.current = result.catch(() => {})
    return result
  }

  // sends what is chosen at this moment, never an older choice, also after "Try again"
  function send(key: Key) {
    if (key === 'appearance') return saveApi('/v1/me/preferences/appearance', {}, current.current.appearance)
    const { list, ...preference } = current.current.lists.find((x) => keyOf(x.list) === key)!
    return saveApi('/v1/me/preferences/lists/{list}', { list }, preference)
  }

  function save(key: Key) {
    waiting.current.add(key)
    void enqueue(async () => {
      if (!waiting.current.delete(key)) return // chosen several times during an earlier request: the last choice is already sent
      let error: ApiError | undefined
      try {
        await send(key)
      } catch (exception) {
        if (!(exception instanceof ApiError)) throw exception
        error = exception
      }
      setFailed((before) => {
        const after = new Map(before)
        if (error) after.set(key, error)
        else after.delete(key)
        return after
      })
    })
  }

  // what is chosen before the api answers stays, and is sent after it
  function reset() {
    return enqueue(async () => {
      await deleteApi('/v1/me/preferences', {})
      const { appearance, lists } = current.current
      show({
        appearance: waiting.current.has('appearance') ? appearance : defaultAppearance,
        lists: lists.filter((x) => waiting.current.has(keyOf(x.list))),
      })
      setFailed(new Map())
    })
  }

  function changeAppearance(changes: Partial<Appearance>) {
    show({ appearance: { ...current.current.appearance, ...changes } })
    save('appearance')
  }

  function changeList(list: string, changes: Partial<ListPreference>) {
    const { lists } = current.current
    const preference = lists.find((x) => x.list === list) ?? { ...noListPreference, list }
    show({ lists: [...lists.filter((x) => x !== preference), { ...preference, ...changes }] })
    save(keyOf(list))
  }

  const [error] = failed.values() // one message for everything
  return (
    <Preferences value={{ appearance, changeAppearance, changeList, lists, reset }}>
      {error && (
        <div className="not-saved">
          <ErrorMessage error={error} text="Your preferences are not saved." onRetry={() => failed.forEach((_, key) => save(key))} />
        </div>
      )}
      {children}
    </Preferences>
  )
}
