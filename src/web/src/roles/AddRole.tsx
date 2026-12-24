import { postApi } from '../api'
import { CreateRole } from '../api-rules'
import { Breadcrumb } from '../shared/Breadcrumb'
import { namePatternText } from '../shared/forms/fieldProblems'
import { SingleFieldForm } from '../shared/forms/SingleFieldForm'
import { useFormPage, usePageState } from '../shared/forms/useFormPage'
import { PageHeading } from '../shared/PageHeading'

// the form for a new role, which is opened after saving
export function AddRole() {
  const list = `/roles${usePageState().listSearch ?? ''}` // as it was when Add was clicked
  const { close, open } = useFormPage(list)

  return (
    <section>
      <Breadcrumb items={[{ label: 'Roles', to: list }]} current="Add" />
      <PageHeading>Add role</PageHeading>
      <SingleFieldForm
        name="Add role"
        label="Name"
        patternText={namePatternText}
        property="Name"
        rules={CreateRole.name}
        onSave={async (name) => {
          const role = await postApi('/v1/roles', { name })
          open(`/roles/${role.id}`)
        }}
        onCancel={close}
      />
    </section>
  )
}
