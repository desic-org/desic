// explains the asterisk of the required fields, above the first field of a form; the stylesheet hides it while the form has none
// not for screen readers, which say at each field whether it is required
export function RequiredNote() {
  return <p className="required-note" aria-hidden="true">* Required</p>
}
