import { useCallback, useEffect, useRef, useState, useSyncExternalStore } from 'react'
import { ApiError, getApi, getSystemMode, onSystemModeChanged, problemTypes, type ApiUrl } from '../api'

interface Result<T> {
  data?: T
  error?: ApiError
  etag?: string
  url?: string // what the result belongs to
}

// loads the data when the component is shown and whenever the url changes; the previous data is kept until the new data arrives
// what was refused because the system was down is loaded again by itself when it no longer is; until then what was already loaded stays, otherwise the page would lose what was typed
// isCurrent: whether the result belongs to the url, and not still to the previous one; without a url nothing is loaded
export function useApi<T>(url: ApiUrl<T> | undefined): Omit<Result<T>, 'url'> & { isCurrent: boolean; reload: () => void; set: (data: T) => void } {
  const [result, setResult] = useState<Result<T>>({})
  const [loadCount, setLoadCount] = useState(0)
  const controllerRef = useRef<AbortController>(null)
  const mode = useSyncExternalStore(onSystemModeChanged, getSystemMode)
  const canRepeat = useRef(true) // only once until something is loaded: otherwise it keeps asking while the instances of the api don't agree about the mode

  useEffect(() => {
    if (url === undefined) return
    const controller = new AbortController() // ignores the response if something else was requested in the meantime
    controllerRef.current = controller
    getApi(url, controller.signal).then(
      ({ data, etag }) => {
        if (controller.signal.aborted) return
        canRepeat.current = true
        setResult({ data, etag, url })
      },
      (reason) => {
        if (controller.signal.aborted) return
        const error = reason instanceof ApiError ? reason : new ApiError(0, { title: String(reason) })
        setResult((before) => (error.type === problemTypes.down && before.url === url ? { ...before, error } : { error, url }))
      },
    )
    return () => controller.abort()
  }, [url, loadCount])

  const reload = useCallback(() => setLoadCount((count) => count + 1), [])

  // also when the refusal arrives after a newer answer that already said it
  const isOverdue = result.error?.type === problemTypes.down && mode !== 'Down'
  useEffect(() => {
    if (!isOverdue || !canRepeat.current) return
    canRepeat.current = false
    reload()
  }, [isOverdue, reload])

  // replaces the loaded value after a successful change, without an ETag, which was the one of the old value; a load still running would overwrite it with older data
  function set(data: T) {
    controllerRef.current?.abort()
    setResult({ data, url })
  }

  return { ...result, isCurrent: result.url === url, reload, set }
}
