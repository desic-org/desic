// the ref of an element that can disappear while it is used, e.g. the filter panel or a badge: the focus then moves to the filter button
export function focusFilterButton(element: HTMLElement | null) {
  return () => {
    if (element?.contains(document.activeElement)) document.querySelector<HTMLElement>('.filter-button')?.focus()
  }
}
