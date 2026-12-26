import { useCallback, useEffect, useRef, useState } from 'react'
import { ApiError, getApi, type ApiUrl } from '../api'

interface Result<T> {
  data?: T
  error?: ApiError
  etag?: string
  url?: string // what the result belongs to
}

// loads the data when the component is shown and whenever the url changes; the previous data is kept until the new data arrives
// isCurrent: whether the result belongs to the url, and not still to the previous one; without a url nothing is loaded
export function useApi<T>(url: ApiUrl<T> | undefined): Omit<Result<T>, 'url'> & { isCurrent: boolean; reload: () => void; set: (data: T) => void } {
  const [result, setResult] = useState<Result<T>>({})
  const [loadCount, setLoadCount] = useState(0)
  const controllerRef = useRef<AbortController>(null)

  useEffect(() => {
    if (url === undefined) return
    const controller = new AbortController() // ignores the response if something else was requested in the meantime
    controllerRef.current = controller
    getApi(url, controller.signal).then(
      ({ data, etag }) => {
        if (!controller.signal.aborted) setResult({ data, etag, url })
      },
      (error) => {
        if (!controller.signal.aborted) setResult({ error: error instanceof ApiError ? error : new ApiError(0, { title: String(error) }), url })
      },
    )
    return () => controller.abort()
  }, [url, loadCount])

  const reload = useCallback(() => setLoadCount((count) => count + 1), [])

  // replaces the loaded value after a successful change, without an ETag, which was the one of the old value; a load still running would overwrite it with older data
  function set(data: T) {
    controllerRef.current?.abort()
    setResult({ data, url })
  }

  return { ...result, isCurrent: result.url === url, reload, set }
}
