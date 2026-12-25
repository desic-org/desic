import { use } from 'react'
import { Breadcrumb } from '../shared/Breadcrumb'
import { SelectField } from '../shared/forms/SelectField'
import { useQuestion } from '../shared/items/useQuestion'
import { PageHeading } from '../shared/PageHeading'
import { Preferences } from '../shared/preferences/preferences'

const themes = [['System', 'Same as my system'], ['Light', 'Light'], ['Dark', 'Dark']] as const
const mainColors = [['Blue', 'Blue'], ['Purple', 'Purple'], ['Teal', 'Teal'], ['Green', 'Green']] as const

// how the signed-in user wants to see the site; a choice is visible and saved right away
export function MyPreferences() {
  const { appearance, changeAppearance, reset } = use(Preferences)
  const question = useQuestion()

  return (
    <section>
      <Breadcrumb items={[{ label: 'Profile', to: '/profile' }]} current="Preferences" />
      <PageHeading>Preferences</PageHeading>
      <SelectField label="Theme" value={appearance.theme} choices={themes} onChange={(theme) => changeAppearance({ theme })} />
      <SelectField label="Main color" value={appearance.mainColor} choices={mainColors} onChange={(mainColor) => changeAppearance({ mainColor })} />
      <p>The columns and the number of items per page are chosen in each list.</p>
      {question.element ?? (
        <div className="actions">
          <button
            id="reset"
            onClick={() =>
              question.ask({ buttonId: 'reset', confirmLabel: 'Reset', onConfirm: reset, text: 'Reset all preferences? This is about the theme, the main color, and the columns and items per page of every list.' })
            }
          >
            Reset all preferences
          </button>
        </div>
      )}
    </section>
  )
}
