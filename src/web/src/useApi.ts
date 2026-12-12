import { useEffect, useRef, useState } from 'react'
import { ApiError, getApiWithEtag, type ApiUrl } from './api'

interface Result<T> {
  data?: T
  error?: ApiError
  etag?: string
}

// loads the data when the component is shown and whenever the url changes; the previous data is kept until the new data arrives
export function useApi<T>(url: ApiUrl<T>): Result<T> & { reload: () => void; set: (data: T, etag?: string) => void } {
  const [result, setResult] = useState<Result<T>>({})
  const [loadCount, setLoadCount] = useState(0)
  const controllerRef = useRef<AbortController>(null)

  useEffect(() => {
    const controller = new AbortController() // ignores the response if something else was requested in the meantime
    controllerRef.current = controller
    getApiWithEtag(url, controller.signal).then(
      ({ data, etag }) => {
        if (!controller.signal.aborted) setResult({ data, etag })
      },
      (error) => {
        if (!controller.signal.aborted) setResult({ error: error instanceof ApiError ? error : new ApiError(0, { title: String(error) }) })
      },
    )
    return () => controller.abort()
  }, [url, loadCount])

  // replaces the loaded value after a successful change; a load still running would overwrite it with older data
  function set(data: T, etag?: string) {
    controllerRef.current?.abort()
    setResult({ data, etag })
  }

  return { ...result, reload: () => setLoadCount((count) => count + 1), set }
}
