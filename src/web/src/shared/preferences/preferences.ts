import { createContext } from 'react'
import type { Appearance } from '../../api'
import { defaultAppearance } from './appearance'

interface PreferencesOfUser {
  appearance: Appearance
  changeAppearance: (changes: Partial<Appearance>) => void
  reset: () => Promise<void> // everything; throws an ApiError
}

// what the signed-in user chose, and how to change it: a choice is visible at once, and saved in the background; filled by PreferencesProvider
export const Preferences = createContext<PreferencesOfUser>({ appearance: defaultAppearance, changeAppearance: () => {}, reset: () => Promise.resolve() })
