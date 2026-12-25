import type { Appearance } from '../../api'

export const defaultAppearance: Appearance = { mainColor: 'Blue', theme: 'System' }

// what <html> gets for each choice, as data-main-color and data-theme, for which index.css has the colors; a default gets nothing
const attributes = {
  mainColor: { Blue: undefined, Green: 'green', Purple: 'purple', Teal: 'teal' } satisfies Record<Appearance['mainColor'], string | undefined>,
  theme: { Dark: 'dark', Light: 'light', System: undefined } satisfies Record<Appearance['theme'], string | undefined>,
}

// a value that this version doesn't know, e.g. from a newer one, becomes the default: otherwise it would be sent back with the next choice, and the api refuses it
export function toKnownAppearance({ mainColor, theme }: Appearance): Appearance {
  return {
    mainColor: Object.hasOwn(attributes.mainColor, mainColor) ? mainColor : defaultAppearance.mainColor,
    theme: Object.hasOwn(attributes.theme, theme) ? theme : defaultAppearance.theme,
  }
}

export function showAppearance({ mainColor, theme }: Appearance) {
  setAttribute('mainColor', attributes.mainColor[mainColor])
  setAttribute('theme', attributes.theme[theme])
}

// the browser keeps a copy, so that the next page has the right colors before the user is known, see public/theme.js
function setAttribute(name: keyof Appearance, value: string | undefined) {
  if (value) document.documentElement.dataset[name] = value
  else delete document.documentElement.dataset[name]
  try {
    if (value) localStorage.setItem(name, value)
    else localStorage.removeItem(name)
  } catch {
    // the browser doesn't allow it: the next page starts with the defaults for a moment
  }
}
