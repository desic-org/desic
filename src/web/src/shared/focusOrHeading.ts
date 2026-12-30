// for a button that can be gone when the focus returns to it, e.g. because the system became read-only: the focus then goes to the heading of the page
export function focusOrHeading(button: HTMLElement | null) {
  ;(button ?? document.querySelector('h1'))?.focus()
}

// the ref of a button that is removed when it works, e.g. "Try again": the focus then moves to the heading of the page, unless the user has moved on to something else
export function keepFocus(button: HTMLButtonElement) {
  return () => {
    if (document.activeElement === button) document.querySelector('h1')?.focus()
  }
}
