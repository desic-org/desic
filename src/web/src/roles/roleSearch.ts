import { UpdateRole } from '../api-rules'
import type { ChoiceSearch } from '../shared/forms/useChoiceSearch'

// to choose a role by typing a part of its name
export const roleSearch = { filter: 'NameContains', maxLength: UpdateRole.name.maxLength, orderBy: ['NameMatch', 'Name'], path: '/v1/roles', text: 'name' } as const satisfies ChoiceSearch
