import { useId } from 'react'

interface Props {
  choices: readonly (readonly [value: string, text: string])[]
  label: string
  name?: string
  onChange: (value: string) => void
  value: string
}

// a dropdown with its label
export function SelectField({ choices, label, name, onChange, value }: Props) {
  const id = useId()
  return (
    <div className="field">
      <label htmlFor={id}>{label}</label>
      <select id={id} name={name} value={value} onChange={(event) => onChange(event.target.value)}>
        {choices.map(([value, text]) => (
          <option key={value} value={value}>{text}</option>
        ))}
      </select>
    </div>
  )
}
