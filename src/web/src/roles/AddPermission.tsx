import type { ComponentProps } from 'react'
import { MarkChoice } from '../shared/forms/MarkChoice'
import { usePermissionChoices } from './usePermissionChoices'

// the field to mark a permission to be added; a component of its own, so that the permissions to choose from are only loaded when the field is opened
export function AddPermission(props: Pick<ComponentProps<typeof MarkChoice>, 'disabled' | 'given' | 'onChoose' | 'onClose'>) {
  return <MarkChoice {...usePermissionChoices()} label="Permission" {...props} />
}
