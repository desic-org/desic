import { useState } from 'react'

// an error of the api is about the value that was sent, so it is shown until that value changes, and not again when it is changed back
export function useErrorUntilChanged(error: string | undefined, value: string): string | undefined {
  const [shown, setShown] = useState<{ error?: string; value?: string }>({ error, value })
  if (shown.error !== error) setShown({ error, value })
  else if (shown.value !== undefined && shown.value !== value) setShown({ error })
  return shown.error === error && shown.value === value ? error : undefined
}
