// an error that appears below a field moves everything under it, so a click on a button there would miss it: the field is left when the button is pressed, and the click only comes after releasing it
let isPressed = false
let waiting: (() => void)[] = []

function release() {
  isPressed = false
  waiting.forEach((callback) => setTimeout(callback))
  waiting = []
}

window.addEventListener('pointerdown', (event) => { isPressed = event.button === 0 }, true)
window.addEventListener('pointerup', release, true)
window.addEventListener('pointercancel', release, true)
window.addEventListener('dragend', release, true) // WebKit ends a drag without the other two

// calls back when the click that is going on is finished, or else soon; a tap on a touch screen is released before the field is left, but its click also comes before a timeout
export function afterClick(callback: () => void) {
  if (isPressed) waiting.push(callback)
  else setTimeout(callback)
}
