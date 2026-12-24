import type { ApiError } from '../../api'

// what a ChoiceField shows in place of its entries; undefined when they are there
export function listStatus({ data, error }: { data?: unknown; error?: ApiError }): string | undefined {
  if (error) return 'The list could not be loaded'
  return data ? undefined : 'Loading...'
}
