import { useState } from 'react'
import { postApi } from '../api'
import { CreateRole } from '../api-rules'
import { Breadcrumb } from '../shared/Breadcrumb'
import { namePatternText } from '../shared/forms/fieldProblems'
import { SingleFieldForm } from '../shared/forms/SingleFieldForm'
import { useFormPage, usePageState } from '../shared/forms/useFormPage'
import { useLeaveQuestion } from '../shared/items/useLeaveQuestion'
import { countMarks, useMarks } from '../shared/items/useMarks'
import { PageHeading } from '../shared/PageHeading'
import { RolePermissions } from './RolePermissions'

// the form for a new role with its permissions, which is opened after saving
export function AddRole() {
  const list = `/roles${usePageState().listSearch ?? ''}` // as it was when Add was clicked
  const { close, open } = useFormPage(list)
  const permissions = useMarks()
  const [adding, setAdding] = useState(false)
  const [hasName, setHasName] = useState(false)
  const { allowLeaving, element: question } = useLeaveQuestion(hasName || permissions.count > 0)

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
        onChange={(name) => setHasName(name.trim() !== '')}
        onSave={async (name) => {
          const role = await postApi('/v1/roles', { name, permissions: permissions.added.map((x) => x.id) })
          allowLeaving()
          open(`/roles/${role.id}`)
        }}
        onCancel={() => {
          allowLeaving()
          close()
        }}
      >
        {(saving) => (
          <>
            <RolePermissions adding={adding} canChange disabled={saving} marks={permissions} permissions={[]} setAdding={setAdding} />
            <p role="status" className="visually-hidden">{countMarks('permission', permissions)}</p>
            {question}
          </>
        )}
      </SingleFieldForm>
    </section>
  )
}
