import { getApi, getUrl, type ApiUrl, type User } from '../api'
import { countOf, maxNames, quote } from '../shared/items/useMarks'
import { useApi } from '../shared/useApi'

const maxCount = 100 // the api returns no more at once

interface Users {
  items: Pick<User, 'id' | 'username'>[]
  totalCount?: number | null
}

const countUsers = (users: Users) => users.totalCount ?? users.items.length

function describeUsers(users: Users) {
  const count = countUsers(users)
  return count === 0 ? 'No user has this role' : `${countOf(count, 'user')} ${count === 1 ? 'has' : 'have'} this role`
}

// how many users have a role, also disabled ones, for who gives it more permissions; without isAllowed nothing is loaded, because the api refuses it
export function useUsersOfRole(id: string, isAllowed: boolean) {
  const url: ApiUrl<Users> = getUrl('/v1/users', { query: { Count: maxCount, IncludeTotalCount: true, RoleId: [id] } })
  const { data: shown, error, isCurrent, reload, set } = useApi(isAllowed ? url : undefined)

  return {
    // before permissions are added: loads the users again, and returns why nothing may be saved when someone has the role that the page didn't count
    check: async () => {
      if (!isAllowed) return undefined
      const { data: users } = await getApi(url)
      set(users)
      const news = shown ? describeNewUsers(shown, users) : countUsers(users) > 0 && `${describeUsers(users)}.`
      return news ? `Nothing was saved. ${news} Check who has it and save again.` : undefined
    },
    error,
    isLoading: isAllowed && !isCurrent,
    reload,
    text: shown && describeUsers(shown),
  }
}

// it compares who, not only how many: someone can get the role while another one loses it
function describeNewUsers(before: Users, after: Users) {
  const added = after.items.filter((user) => !before.items.some((x) => x.id === user.id))
  const more = countUsers(after) - countUsers(before)
  if (added.length === 0 && more <= 0) return undefined
  if (countUsers(before) > before.items.length) return 'The users with this role have changed.' // the api didn't return all of them, so nobody knows who is new
  const count = Math.max(added.length, more)
  const who = count > maxNames || count > added.length ? countOf(count, 'user') : quote(added.map((x) => x.username)) // more than added: the api didn't return all of the new ones
  return `${who} ${count === 1 ? 'has' : 'have'} this role now too.`
}
