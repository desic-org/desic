import { createContext, use } from 'react'
import type { Appearance, ListPreference, UserPreferences } from '../../api'
import { defaultAppearance } from './appearance'

interface PreferencesOfUser {
  appearance: Appearance
  changeAppearance: (changes: Partial<Appearance>) => void
  changeList: (list: string, changes: Partial<ListPreference>) => void
  lists: UserPreferences['lists']
  reset: () => Promise<void> // everything; throws an ApiError
}

// what the signed-in user chose, and how to change it: a choice is visible at once, and saved in the background; filled by PreferencesProvider
export const Preferences = createContext<PreferencesOfUser>({
  appearance: defaultAppearance,
  changeAppearance: () => {},
  changeList: () => {},
  lists: [],
  reset: () => Promise.resolve(),
})

export const noListPreference: ListPreference = { addedColumns: [], hiddenColumns: [] }

// what the user chose for one list, by its path of the api, e.g. /v1/people, which the api of the preferences knows as people
export function useListPreference(path: string) {
  const { changeList, lists } = use(Preferences)
  const list = path.replace(/^\/v\d+\//, '')
  const preference: ListPreference = lists.find((x) => x.list === list) ?? noListPreference
  return { change: (changes: Partial<ListPreference>) => changeList(list, changes), preference }
}
