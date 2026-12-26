// for a button that can be gone when the focus returns to it, e.g. because the system became read-only: the focus then goes to the heading of the page
export function focusOrHeading(button: HTMLElement | null) {
  ;(button ?? document.querySelector('h1'))?.focus()
}
