import { useEffect, useRef, useState, type ReactNode } from 'react'
import { ApiError, type ApiUrl } from '../../api'
import { ErrorMessage } from '../ErrorMessage'
import { PageHeading } from '../PageHeading'
import { useApi } from '../useApi'
import { useFormPage } from './useFormPage'

interface Props<Item, Body> {
  // the form; onReload is for after someone else changed the item
  children: (form: { item: Item; onCancel: () => void; onReload: () => void; onSave: (body: Body) => Promise<void> }) => ReactNode
  heading: string
  onSaved?: (item: Item) => void
  parent: string // the page to return to
  path: (item?: Item) => ReactNode // the Breadcrumb; without the item until it is loaded
  save: (body: Body, etag: string) => Promise<{ data: Item }>
  url: ApiUrl<Item>
}

// loads an item with its ETag, shows a form for it, and returns to the parent after saving or cancelling
export function EditPage<Item, Body>(props: Props<Item, Body>) {
  const [reloads, setReloads] = useState(0)
  // the key starts anew, so that the form has the values and the version of now, instead of saving the old values over them
  return <Content key={reloads} {...props} isReload={reloads > 0} onReload={() => setReloads(reloads + 1)} />
}

function Content<Item, Body>({ children, heading, isReload, onReload, onSaved, parent, path, save, url }: Props<Item, Body> & { isReload: boolean; onReload: () => void }) {
  const { data: item, error, etag } = useApi(url)
  const { close } = useFormPage(parent)
  const headingElement = useRef<HTMLHeadingElement>(null)

  // the button that had the focus, Reload or Try again, is gone; Layout does this when the page is opened
  useEffect(() => {
    if (isReload) headingElement.current?.focus()
  }, [isReload])

  return (
    <section>
      {path(item)}
      <PageHeading ref={headingElement}>{heading}</PageHeading>
      {!item && !error && <p>Loading...</p>}
      {error && <ErrorMessage error={error} onRetry={onReload} />}
      {item && !etag && <ErrorMessage error={new ApiError(0, { title: 'This can not be changed, because its version is unknown.' })} />}
      {item &&
        etag &&
        children({
          item,
          onCancel: close,
          onReload,
          onSave: async (body) => {
            const { data } = await save(body, etag)
            onSaved?.(data) // also when another page was opened in the meantime
            close()
          },
        })}
    </section>
  )
}
