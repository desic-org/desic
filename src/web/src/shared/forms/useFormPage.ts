import { useEffect, useRef } from 'react'
import { useLocation, useNavigate } from 'react-router'

// the history state of the links between a list, its items and their forms; empty e.g. after opening the address itself
export interface PageState {
  listSearch?: string // the filters, order, page size and page of the list, to return to it as it was
  fromParent?: true // the page that a form returns to is the previous step of the back button
}

export function usePageState(): PageState {
  return (useLocation().state as PageState | null) ?? {}
}

// for a page with a form, which is left after saving or cancelling; parent is the page it returns to
export function useFormPage(parent: string) {
  const navigate = useNavigate()
  const { fromParent, listSearch } = usePageState()
  const isOpen = useRef(false)

  // true while this page is the open one; the api can answer after another page, or this one anew, was opened
  useEffect(() => {
    isOpen.current = true
    return () => {
      isOpen.current = false
    }
  }, [])

  // only once, and not when this page was closed in the meantime: that would throw away what was started on the page opened since
  function leave(action: () => unknown) {
    if (!isOpen.current) return
    isOpen.current = false
    void action()
  }

  const replaceBy = (path: string) => navigate(path, { replace: true, state: { listSearch } satisfies PageState })
  return {
    // a step back instead of a new one: that would leave a second copy of the parent behind the back button, which then seems to do nothing
    close: () => leave(() => (fromParent ? navigate(-1) : replaceBy(parent))),
    // another page in place of the form, so that going back doesn't show the form again
    open: (path: string) => leave(() => replaceBy(path)),
  }
}
