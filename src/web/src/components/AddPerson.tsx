import { postApi } from '../api'
import { useFormPage, usePageState } from '../useFormPage'
import { Breadcrumb } from './Breadcrumb'
import { PageHeading } from './PageHeading'
import { PersonForm } from './PersonForm'

// the form for a new person, who is opened after saving
export function AddPerson() {
  const list = `/people${usePageState().listSearch ?? ''}` // as it was when Add was clicked
  const { close, open } = useFormPage(list)

  return (
    <section>
      <Breadcrumb items={[{ label: 'People', to: list }]} current="Add" />
      <PageHeading>Add person</PageHeading>
      <PersonForm
        noValue="Not set"
        name="Add person"
        providerDescription="From the identity provider"
        onSave={async (body) => {
          const person = await postApi('/v1/people', body)
          open(`/people/${person.id}`)
        }}
        onCancel={close}
      />
    </section>
  )
}
