import { useRef, type ChangeEvent } from 'react'
import { chooseCountry, countryChoices, formatPhoneNumber, getSentNumber, isSameNumber, leavePhoneNumber, readPhoneNumber, typePhoneNumber, type PhoneInput, type SavedPhone } from '../phoneNumbers'
import type { FieldProblem } from '../fieldProblems'
import { ChoiceField } from './ChoiceField'
import { TextField } from './TextField'

interface Props {
  check: () => FieldProblem | undefined // for a number that is possible
  error?: string
  number: number // of the row, for the labels
  onChange: (value: PhoneInput) => void
  rowKey: number // for the focus after adding the row
  saved?: SavedPhone // a saved number only changes when someone changes it, also when it would be written differently
  value: PhoneInput
}

// a country and a phone number, which is formatted while it is typed
export function PhoneNumberField({ check, error, number, onChange, rowKey, saved, value }: Props) {
  const group = useRef<HTMLDivElement>(null)
  const label = `Phone number ${number}`

  function findProblem() {
    const result = readPhoneNumber(value, label)
    return 'problem' in result ? result.problem : check()
  }

  // another country is chosen for what was typed: the text can have got a 0 or another prefix since, or lost one, which belongs to the country of that moment
  const typed = useRef<PhoneInput>(saved ? { country: saved.country, text: formatPhoneNumber(saved.number) } : value)

  // only at the end of the text: after deleting or changing something in the middle the cursor would move, so that is formatted when the field is left
  function type(event: ChangeEvent<HTMLInputElement>) {
    const { selectionStart, value: text } = event.target
    const { inputType, isComposing } = event.nativeEvent as InputEvent
    typed.current = typePhoneNumber({ country: value.country, text }, !isComposing && selectionStart === text.length && (inputType ?? 'insert').startsWith('insert'), saved)
    onChange(typed.current)
  }

  function choose(country: string) {
    if (country === value.country) return
    const isComplete = typed.current.country === '' && typed.current.text.startsWith('+') // "No country" then gives it back, otherwise the complete number of the country that is shown
    onChange(chooseCountry(country || isComplete ? typed.current : value, country))
  }

  return (
    <div className="phone" ref={group}>
      <ChoiceField
        label={`Country ${number}`}
        choices={countryChoices}
        emptyText="No country"
        value={value.country}
        onChange={choose}
        data-row={value.country ? undefined : rowKey}
      />
      <TextField
        label={label}
        type="tel"
        required
        value={value.text}
        error={error}
        group={group}
        check={findProblem}
        sent={getSentNumber(value, saved)}
        onBlur={(event) => {
          if (document.activeElement === event.target) return // going to another window
          if (!(saved && isSameNumber(value, saved))) onChange(leavePhoneNumber(value))
          else if (value.text !== value.text.trim()) onChange({ ...value, text: value.text.trim() }) // the saved number is not written differently
        }}
        onChange={(_, event) => event && type(event)} // not when the text field removes spaces at the start or the end: they don't matter until it is left
        data-row={value.country ? rowKey : undefined}
      />
    </div>
  )
}
