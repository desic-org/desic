import { useLayoutEffect, useRef, useState, type ReactNode } from 'react'
import { ApiError, deleteApi, saveApi, type Appearance, type UserPreferences } from '../../api'
import { ErrorMessage } from '../ErrorMessage'
import { defaultAppearance, showAppearance, toKnownAppearance } from './appearance'
import { Preferences } from './preferences'

interface Chosen {
  appearance: Appearance
}

type Key = 'appearance' // what is saved with one request, by the last part of its address

// saved: what the api has when the user is loaded; after that only this component changes it
// a choice is visible at once and saved in the background; when that fails it stays visible, with a message above the page
export function PreferencesProvider({ children, saved }: { children: ReactNode; saved: UserPreferences }) {
  const [chosen, setChosen] = useState<Chosen>(() => ({ appearance: toKnownAppearance(saved.appearance ?? defaultAppearance) }))
  const [failed, setFailed] = useState<ReadonlyMap<Key, ApiError>>(new Map())
  const current = useRef(chosen) // the same as chosen, for a request that is sent later
  const waiting = useRef(new Set<Key>()) // what still has to be sent
  const lastRequest = useRef(Promise.resolve())
  const { appearance } = chosen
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
  function send() {
    return saveApi('/v1/me/preferences/appearance', {}, current.current.appearance)
  }

  function save(key: Key) {
    waiting.current.add(key)
    void enqueue(async () => {
      if (!waiting.current.delete(key)) return // chosen several times during an earlier request: the last choice is already sent
      let error: ApiError | undefined
      try {
        await send()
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
      if (!waiting.current.has('appearance')) show({ appearance: defaultAppearance })
      setFailed(new Map())
    })
  }

  function changeAppearance(changes: Partial<Appearance>) {
    show({ appearance: { ...current.current.appearance, ...changes } })
    save('appearance')
  }

  const [error] = failed.values()
  return (
    <Preferences value={{ appearance, changeAppearance, reset }}>
      {error && (
        <div className="not-saved">
          <ErrorMessage error={error} text="Your preferences are not saved." onRetry={() => failed.forEach((_, key) => save(key))} />
        </div>
      )}
      {children}
    </Preferences>
  )
}
