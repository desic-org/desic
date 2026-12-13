const format = new Intl.DateTimeFormat(undefined, { dateStyle: 'medium', timeStyle: 'short' })

// a moment, e.g. when something was created, in the format and time zone of the browser
export function DateTime({ value }: { value: string }) {
  return <time dateTime={value}>{format.format(new Date(value))}</time>
}
