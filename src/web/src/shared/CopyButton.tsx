import { useEffect, useState } from 'react'

// a button that copies a value, right behind that value; for a moment it shows a check mark, which moves nothing around it, and tells screen readers "Copied"
// label: how the button is named when the value itself is no name to read aloud, e.g. "id"
export function CopyButton({ label, value }: { label?: string; value: string }) {
  const [result, setResult] = useState<'Copied' | 'Not copied'>()
  const isCopied = result === 'Copied'
  const name = `Copy ${label ?? value}`

  useEffect(() => {
    if (!isCopied) return // "Not copied" stays until the next click
    const timer = setTimeout(() => setResult(undefined), 3000)
    return () => clearTimeout(timer)
  }, [isCopied])

  async function copy() {
    setResult(undefined) // so that another click is also told to screen readers
    try {
      await navigator.clipboard.writeText(value)
      setResult('Copied')
    } catch {
      setResult('Not copied') // the browser can refuse it
    }
  }

  return (
    <span className="copy">
      <button type="button" aria-label={name} title={name} onClick={copy}>
        <svg viewBox="0 0 16 16" aria-hidden="true"><path d={isCopied ? 'M3 8.5l3.5 3.5L13 4.5' : 'M5.5 5.5h8v8h-8zM10.5 5.5v-3h-8v8h3'} /></svg>
      </button>
      <span role="status" className={isCopied ? 'visually-hidden' : undefined}>{result}</span>
    </span>
  )
}
