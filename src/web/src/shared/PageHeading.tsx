import { useEffect, type Ref } from 'react'

// the heading of a page, also shown as the title of the browser tab; Layout moves the focus to it when another page is shown
export function PageHeading({ children, ref }: { children: string; ref?: Ref<HTMLHeadingElement> }) {
  useEffect(() => {
    document.title = `${children} - Desic`
  }, [children])
  return (
    <h1 ref={ref} tabIndex={-1}>
      {children}
    </h1>
  )
}
