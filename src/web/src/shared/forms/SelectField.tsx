import { useId } from 'react'

interface Props<Value extends string> {
  choices: readonly (readonly [value: Value, text: string])[]
  label: string
  name?: string
  onChange: (value: Value) => void
  value: Value
}

// a dropdown with its label
export function SelectField<Value extends string>({ choices, label, name, onChange, value }: Props<Value>) {
  const id = useId()
  return (
    <div className="field">
      <label htmlFor={id}>{label}</label>
      <select id={id} name={name} value={value} onChange={(event) => onChange(event.target.value as Value)}>
        {choices.map(([value, text]) => (
          <option key={value} value={value}>{text}</option>
        ))}
      </select>
    </div>
  )
}
