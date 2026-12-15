import { useRef, type ChangeEvent } from 'react'
import { chooseCountry, countryChoices, formatPhoneNumber, isSameNumber, leavePhoneNumber, typePhoneNumber, type PhoneInput } from '../phoneNumbers'
import { ChoiceField } from './ChoiceField'
import { TextField } from './TextField'

interface Props {
  error?: string
  number: number // of the row, for the labels
  onChange: (value: PhoneInput) => void
  rowKey: number // for the focus after adding the row
  saved?: PhoneInput & { number: string } // a saved number only changes when someone changes it, also when it would be written differently
  value: PhoneInput
}

// a country and a phone number, which is formatted while it is typed
export function PhoneNumberField({ error, number, onChange, rowKey, saved, value }: Props) {
  // another country is chosen for what was typed: the text can have got a 0 or another prefix since, or lost one, which belongs to the country of that moment
  const typed = useRef<PhoneInput>(saved ? { country: saved.country, text: formatPhoneNumber(saved.number) } : value)

  // only at the end of the text: after deleting or changing something in the middle the cursor would move, so that is formatted when the field is left
  function type(event: ChangeEvent<HTMLInputElement>) {
    const { selectionStart, value: text } = event.target
    const { inputType, isComposing } = event.nativeEvent as InputEvent
    typed.current = typePhoneNumber({ country: value.country, text }, !isComposing && selectionStart === text.length && (inputType ?? 'insert').startsWith('insert'))
    onChange(typed.current)
  }

  function choose(country: string) {
    if (country === value.country) return
    const isComplete = typed.current.country === '' && typed.current.text.startsWith('+') // "No country" then gives it back, otherwise the complete number of the country that is shown
    onChange(chooseCountry(country || isComplete ? typed.current : value, country))
  }

  return (
    <div className="phone">
      <ChoiceField
        label={`Country ${number}`}
        choices={countryChoices}
        emptyText="No country"
        value={value.country}
        onChange={choose}
        data-row={value.country ? undefined : rowKey}
      />
      <TextField
        label={`Phone number ${number}`}
        type="tel"
        required
        value={value.text}
        error={error}
        onBlur={() => !(saved && isSameNumber(value, saved)) && onChange(leavePhoneNumber(value))}
        onChange={(_, event) => event && type(event)} // not when the text field removes spaces at the start or the end: they don't matter until it is left
        data-row={value.country ? rowKey : undefined}
      />
    </div>
  )
}
