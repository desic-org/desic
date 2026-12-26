import { createContext, useEffect, useState, useSyncExternalStore } from 'react'
import { getRefusalMessage, getSystemMode, getUrl, onSystemModeChanged, type ApiError, type CurrentUser, type SystemMode, type SystemStatus } from '../api'
import { useApi } from './useApi'

// the mode of the system as the last answer of the api said it, so an open page only notices a change with its next request
export function useSystemMode(): SystemMode {
  return useSyncExternalStore(onSystemModeChanged, getSystemMode)
}

// the message of the last answer that was refused because the system is down
export function useRefusalMessage() {
  return useSyncExternalStore(onSystemModeChanged, getRefusalMessage)
}

// the user for the pages while the system is read-only: a page hides what the user has no permission for, so it only gets the ones to look at something, and the one to switch back
export function withoutChanges(user: CurrentUser): CurrentUser {
  return { ...user, permissions: user.permissions.filter((x) => x.split('.')[1].startsWith('read') || x === 'system.manage-mode') }
}

interface LoadedSystemStatus {
  error?: ApiError
  message?: string | null // not the one of another mode, so none until the one of now is loaded
  reload: () => void // call it after changing the status
  status?: SystemStatus
}

// the status with the message, filled by App, which loads it when it is needed; never load it anywhere else:
// two places would keep each other loading while the instances of the api don't agree about the mode, e.g. while they restart with another setting
export const LoadedSystemStatus = createContext<LoadedSystemStatus>({ reload: () => {} })

// only for App; loads the status again when it isn't about the mode of now, once per change
export function useSystemStatus(isNeeded: boolean): LoadedSystemStatus {
  const mode = useSystemMode()
  const { data, error, reload } = useApi(isNeeded ? getUrl('/v1/system-status') : undefined)
  const [previous, setPrevious] = useState<SystemStatus>() // of an earlier time that it was needed, which useApi keeps
  if (!isNeeded && data !== previous) setPrevious(data)
  const status = data === previous ? undefined : data
  const isOutdated = isNeeded && status !== undefined && status.mode !== mode
  useEffect(() => {
    if (isOutdated) reload()
  }, [isOutdated, mode, reload])
  return { error, message: isOutdated ? undefined : status?.message, reload, status }
}
