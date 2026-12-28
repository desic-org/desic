import type { ComponentProps } from 'react'

// the trash can of a row; label says what it removes, for screen readers and as the tooltip, since it is only an icon
// isMarked: "Undo" instead, for a row that is only marked to be removed or added; it is the same button, so it keeps the focus
export function RemoveButton({ isMarked = false, label, ...props }: { isMarked?: boolean; label: string } & Pick<ComponentProps<'button'>, 'disabled' | 'id' | 'onClick'>) {
  return (
    <button {...props} type="button" className={isMarked ? undefined : 'icon'} aria-label={label} title={isMarked ? undefined : label}>
      {isMarked ? 'Undo' : <svg viewBox="0 0 16 16" aria-hidden="true"><path d="M2.5 4.5h11M6 4.5v-2h4v2M4 4.5l.6 9h6.8l.6-9M6.7 7v4M9.3 7v4" /></svg>}
    </button>
  )
}
