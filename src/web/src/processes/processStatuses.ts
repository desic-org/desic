import type { ProcessStatus } from '../api'

// the word for each status, in the order of a process; a status of the api without a word doesn't compile
export const processStatuses: Record<ProcessStatus, string> = {
  NotStarted: 'Not started',
  Started: 'Started',
  Failed: 'Failed',
  Completed: 'Completed',
}
