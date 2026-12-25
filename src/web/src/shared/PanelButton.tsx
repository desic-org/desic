import { useEffect, useId, useRef, useState, type ReactNode } from 'react'

// a button that opens a panel; it closes with Escape, with the button, and by clicking or going anywhere else
// children gets the id for the element of the panel, and a function that closes it; give that element a tabIndex of -1: the focus then stays in it after a click between its fields, so that Escape still closes it
// label: for a screen reader, when it has to say more than the text; it has to contain the text, for who says it to click the button
export function PanelButton({
  children,
  className,
  icon,
  label,
  text,
}: {
  children: (id: string, close: () => void) => ReactNode
  className?: string
  icon: ReactNode
  label?: string
  text: string
}) {
  const id = useId()
  const [isOpen, setIsOpen] = useState(false)
  const container = useRef<HTMLDivElement>(null)
  const button = useRef<HTMLButtonElement>(null)

  useEffect(() => {
    if (!isOpen) return
    const isInside = (event: Event) => event.composedPath().includes(container.current!) // also when the click removed what was clicked on, e.g. a suggestion
    let pressedInside = false // selecting text by dragging can end outside, which is not a click elsewhere
    const press = (event: Event) => {
      pressedInside = isInside(event)
    }
    const close = (event: Event) => {
      if (!isInside(event) && !(event.type === 'click' && pressedInside)) setIsOpen(false)
    }
    // doesn't close on pointerdown: that can move the focus to the button, which scrolls to it, and the click would then miss what was clicked on
    const listeners = [['pointerdown', press], ['click', close], ['focusin', close]] as const
    listeners.forEach(([type, listener]) => document.addEventListener(type, listener))
    return () => listeners.forEach(([type, listener]) => document.removeEventListener(type, listener))
  }, [isOpen])

  function closeWithKey() {
    button.current?.focus() // otherwise the focus is lost with the panel
    setIsOpen(false)
  }

  return (
    <div ref={container} onKeyDown={(event) => event.key === 'Escape' && !event.nativeEvent.isComposing && closeWithKey()}>
      <button ref={button} className={className} aria-expanded={isOpen} aria-controls={isOpen ? id : undefined} aria-label={label} onClick={() => setIsOpen(!isOpen)}>
        {icon}
        {text}
      </button>
      {isOpen && children(id, () => setIsOpen(false))}
    </div>
  )
}
