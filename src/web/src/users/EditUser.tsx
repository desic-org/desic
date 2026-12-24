import { useParams } from 'react-router'
import { getUrl, putApi, type User } from '../api'
import { UpdateUser } from '../api-rules'
import type { PageProps } from '../app/pages'
import { Breadcrumb } from '../shared/Breadcrumb'
import { EditPage } from '../shared/forms/EditPage'
import { usernamePatternText } from '../shared/forms/fieldProblems'
import { SingleFieldForm } from '../shared/forms/SingleFieldForm'
import { usePageState } from '../shared/forms/useFormPage'

// the form for the username of a user
export function EditUser({ user: currentUser, onOwnAccessChanged }: PageProps) {
  const id = useParams().id!
  const { listSearch } = usePageState()
  const parent = `/users/${id}`

  return (
    <EditPage<User, string>
      heading="Edit user"
      onSaved={(user) => {
        if (user.id === currentUser.id) onOwnAccessChanged() // the profile shows the own username
      }}
      parent={parent}
      path={(user) => <Breadcrumb items={[{ label: 'Users', to: `/users${listSearch ?? ''}` }, { label: user?.username ?? 'User', to: parent, state: { listSearch } }]} current="Edit" />}
      save={(username, etag) => putApi('/v1/users/{id}', { id }, { username }, etag)}
      url={getUrl('/v1/users/{id}', { path: { id } })}
    >
      {({ item, ...form }) => (
        <SingleFieldForm
          name="Edit user"
          initialValue={item.username}
          label="Username"
          description="Someone else can register with the old username afterwards."
          patternText={usernamePatternText}
          property="Username"
          rules={UpdateUser.username}
          {...form}
        />
      )}
    </EditPage>
  )
}
