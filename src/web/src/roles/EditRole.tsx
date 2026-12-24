import { useParams } from 'react-router'
import { getUrl, putApi, type Role } from '../api'
import { UpdateRole } from '../api-rules'
import { Breadcrumb } from '../shared/Breadcrumb'
import { EditPage } from '../shared/forms/EditPage'
import { namePatternText } from '../shared/forms/fieldProblems'
import { SingleFieldForm } from '../shared/forms/SingleFieldForm'
import { usePageState } from '../shared/forms/useFormPage'

// the form for the name of a role; the api only accepts it from someone who has all permissions of the role
export function EditRole() {
  const id = useParams().id!
  const { listSearch } = usePageState()
  const parent = `/roles/${id}`

  return (
    <EditPage<Role, string>
      heading="Edit role"
      parent={parent}
      path={(role) => <Breadcrumb items={[{ label: 'Roles', to: `/roles${listSearch ?? ''}` }, { label: role?.name ?? 'Role', to: parent, state: { listSearch } }]} current="Edit" />}
      save={(name, etag) => putApi('/v1/roles/{id}', { id }, { name }, etag)}
      url={getUrl('/v1/roles/{id}', { path: { id } })}
    >
      {({ item, ...form }) => (
        <SingleFieldForm name="Edit role" initialValue={item.name} label="Name" patternText={namePatternText} property="Name" rules={UpdateRole.name} {...form} />
      )}
    </EditPage>
  )
}
