import { use, useLayoutEffect, useRef, useState } from 'react'
import { flushSync } from 'react-dom'
import { PageHeading } from '../shared/PageHeading'
import { LoadedSystemStatus, useRefusalMessage } from '../shared/systemMode'
import { SystemModeForm } from '../system/SystemModeForm'

// in place of everything below the header while the system is down; the page that was open is still there, hidden by App
// hasPage: whether there is such a page, on which someone can have typed something
export function Down({ hasPage }: { hasPage: boolean }) {
  const { reload, status } = use(LoadedSystemStatus)
  const refusalMessage = useRefusalMessage()
  const [changing, setChanging] = useState(false)
  const heading = useRef<HTMLHeadingElement>(null)
  const form = useRef<HTMLDivElement>(null)
  const changeButton = useRef<HTMLButtonElement>(null)
  const message = status?.mode === 'Down' ? status.message : refusalMessage // there is no status for someone who isn't registered, nor without the database

  useLayoutEffect(() => heading.current!.focus(), [])

  // the element that had the focus is gone then
  function showForm(isShown: boolean, getFocus: () => HTMLElement | null | undefined) {
    flushSync(() => setChanging(isShown))
    getFocus()?.focus()
  }

  return (
    <section>
      <PageHeading ref={heading}>Down for maintenance</PageHeading>
      <p>{message ?? "This site can't be used at the moment. Please come back later."}</p>
      {hasPage && <p>What you didn't save yet is still there when the site works again, as long as you keep this page open.</p>}
      <div className="actions">
        {/* only the status, whose answer has the mode of now: loading the user again can remove the page that was open, e.g. when the session ended */}
        <button className="primary" onClick={reload}>Try again</button>
        {status?.canChange && !changing && <button ref={changeButton} onClick={() => showForm(true, () => form.current?.querySelector('select'))}>Change the mode</button>}
      </div>
      {status && changing && (
        <div ref={form}>
          <SystemModeForm
            status={status}
            onCancel={() => showForm(false, () => changeButton.current)}
            onSaved={() => {
              reload()
              showForm(false, () => heading.current) // only when it is still down, with another message
            }}
          />
        </div>
      )}
    </section>
  )
}
