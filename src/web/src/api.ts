// requests go to the bff (same address as this page), which forwards them to the api with the user's access token
import type { components, paths } from './api-types' // generated, see the readme

export type Appearance = components['schemas']['UserAppearance']
export type CountryList = components['schemas']['ListIso3166CountriesResult']
export type CountryOrderingProperty = components['schemas']['Iso3166CountriesOrderingProperty']
export type CurrentUser = components['schemas']['CurrentUser']
export type EntityTypeList = components['schemas']['ListEntityTypesResult']
export type EntityTypeOrderingProperty = components['schemas']['EntityTypesOrderingProperty']
export type LabelList = components['schemas']['ListLabelsResult']
export type LabelOrderingProperty = components['schemas']['LabelsOrderingProperty']
export type Process = components['schemas']['Process']
export type ProcessList = components['schemas']['ListProcessesResult']
export type ProcessOrderingProperty = components['schemas']['ProcessesOrderingProperty']
export type ProcessStatus = components['schemas']['ProcessStatus']
export type ListPreference = components['schemas']['UpdateUserListPreference']
export type Person = components['schemas']['Person']
export type PersonList = components['schemas']['ListPeopleResult']
export type PersonOrderingProperty = components['schemas']['PeopleOrderingProperty']
export type Role = components['schemas']['Role']
export type RoleList = components['schemas']['ListRolesResult']
export type RoleOrderingProperty = components['schemas']['RolesOrderingProperty']
export type SystemMode = components['schemas']['SystemMode']
export type SystemStatus = components['schemas']['SystemStatus']
export type UpdateContactDetails = components['schemas']['UpdateContactDetails']
export type User = components['schemas']['User']
export type UserAccess = components['schemas']['UserAccess']
export type UserList = components['schemas']['ListUsersResult']
export type UserOrderingProperty = components['schemas']['UsersOrderingProperty']
export type UserPreferences = components['schemas']['UserPreferences']
type Problem = components['schemas']['ValidationProblemDetails'] // the other errors have the same properties, except for errors

type PathsWith<Method extends string> = { [P in keyof paths]: paths[P] extends Record<Method, object> ? P : never }[keyof paths]
type GetParameters<P extends keyof paths> = paths[P] extends { get: { parameters: infer T } } ? Pick<T, Extract<keyof T, 'path' | 'query'>> : never
type GetResult<P extends keyof paths> = paths[P] extends { get: { responses: { 200: { content: { 'application/json': infer T } } } } } ? T : never
type PostBody<P extends keyof paths> = paths[P] extends { post: { requestBody: { content: { 'application/json': infer T } } } } ? T : never
type PostResult<P extends keyof paths> = paths[P] extends { post: { responses: { 201: { content: { 'application/json': infer T } } } } } ? T : never

// the paths that change several things of an item together
type PathWithChanges = Extract<PathsWith<'post'>, `${string}/changes`>

type PutBody<P extends keyof paths> = paths[P] extends { put: { requestBody: { content: { 'application/json': infer T } } } } ? T : never
type PutResult<P extends keyof paths> = paths[P] extends { put: { responses: { 200: { content: { 'application/json': infer T } } } } } ? T : never
// the paths whose put has no body, because the address says everything, e.g. a permission of a role
type PathsToAdd = { [P in PathsWith<'put'>]: paths[P] extends { put: { requestBody: object } } ? never : P }[PathsWith<'put'>]
// the path parameters of put and delete; an empty object when the path has none
type PathParameters<P extends keyof paths> = PathOf<paths[P] extends { put: infer O } ? O : paths[P] extends { delete: infer O } ? O : never>
type PathOf<Operation> = Operation extends { parameters: { path: infer T } } ? T : Record<string, never>

// the paths that have a parameter in the address when loading
type PathWithParameter<Parameter extends string> = { [P in keyof paths]: paths[P] extends { get: { parameters: { query?: infer Q } } } ? (Parameter extends keyof Q ? P : never) : never }[keyof paths]

// the paths of the lists that are divided into pages and whose items have an id, with their parameters, their items, and what the api can sort them by
type PagedPath = PathWithParameter<'StartIndex'>
export type ListPath = { [P in PagedPath]: GetResult<P> extends { items: { id: string }[] } ? P : never }[PagedPath]
export type ListQuery<P extends ListPath> = paths[P] extends { get: { parameters: { query?: infer Q } } } ? NonNullable<Q> : never
export type ListItem<P extends ListPath> = GetResult<P> extends { items: (infer Item extends { id: string })[] } ? Item : never
export type ListOrderingProperty<P extends ListPath> = ListQuery<P> extends { OrderBy?: (infer Property extends string)[] } ? Property : never
// the paths of a single item that can also return a deleted one (?Deleted=Only)
export type ItemPath = Extract<PathWithParameter<'Deleted'>, `${string}/{id}`>
// the lists whose items can also be loaded one by one
export type ListPathWithItem = { [P in ListPath]: `${P}/{id}` extends ItemPath ? P : never }[ListPath]
interface ListResult<P extends ListPath> {
  items: ListItem<P>[]
  startIndex: number
  totalCount?: number | null
}

type QueryValue = boolean | number | string | undefined

// created by getUrl, remembers the type of the response; the property only exists for the compiler
export type ApiUrl<T> = string & { readonly result: T }

export class ApiError extends Error {
  readonly errors: Record<string, string[]> // validation errors by property of the body, e.g. Username
  readonly status: number // 0 when there was no response
  readonly type?: string

  constructor(status: number, problem: Problem) {
    const errors = problem.errors ?? {}
    super(Object.values(errors).flat().join(' ') || problem.detail || problem.title || `The request failed (${status})`)
    this.errors = errors
    this.status = status
    this.type = problem.type ?? undefined
  }
}

export const problemTypes = {
  down: 'urn:problem-type:down',
  readOnly: 'urn:problem-type:read-only',
  usernameExists: 'urn:problem-type:username-exists',
  userNotRegistered: 'urn:problem-type:user-not-registered',
}

// the mode of the system, which every answer of the api has in a header; components get it from useSystemMode
let systemMode: SystemMode = 'Normal'
let refusalMessage: string | undefined // of the last answer that was refused because the system is down; for who can't load the status
let requestCount = 0
let requestOfMode = 0 // the number of the request whose answer said it
const modeListeners = new Set<() => void>()

export const getSystemMode = () => systemMode
export const getRefusalMessage = () => refusalMessage

export function onSystemModeChanged(listener: () => void) {
  modeListeners.add(listener)
  return () => {
    modeListeners.delete(listener)
  }
}

// without a session (401) the api doesn't tell the mode, and signing in has to be possible, also when it was down before
// something between the site and the api can remove the header: a refusal because the system is down also counts without it, and the status says the mode itself, otherwise nothing would end it
function updateSystemMode(request: number, response: Response, problem?: Problem, modeOfStatus?: SystemMode) {
  const isRefusal = problem?.type === problemTypes.down
  const mode = response.status === 401 ? 'Normal' : isRefusal ? 'Down' : ((response.headers.get('System-Mode') as SystemMode | null) ?? modeOfStatus)
  if (!mode || request < requestOfMode) return // the answer to an older request can arrive later
  requestOfMode = request
  const message = isRefusal ? (problem.detail ?? undefined) : refusalMessage
  if (mode === systemMode && message === refusalMessage) return
  systemMode = mode
  refusalMessage = message
  modeListeners.forEach((listener) => listener())
}

// e.g. getUrl('/v1/users/{id}', { path: { id } }); the parameters can only be omitted if none are required
export function getUrl<P extends PathsWith<'get'>>(
  path: P,
  ...[parameters]: Partial<GetParameters<P>> extends GetParameters<P> ? [GetParameters<P>?] : [GetParameters<P>]
): ApiUrl<GetResult<P>> {
  const values = (parameters ?? {}) as { path?: Record<string, string>; query?: Record<string, QueryValue | QueryValue[]> }
  const query = new URLSearchParams()
  for (const [name, value] of Object.entries(values.query ?? {})) {
    for (const item of [value].flat()) {
      if (item !== undefined) query.append(name, String(item))
    }
  }
  const url = fillPath(path, values.path)
  return (query.size > 0 ? `${url}?${query}` : url) as ApiUrl<GetResult<P>>
}

// for a list that is divided into pages, whatever its path is; the query isn't checked here, the types of ListPage limit it to what the path has
export function getListUrl<P extends ListPath>(path: P, query: Record<string, QueryValue | QueryValue[]>): ApiUrl<ListResult<P>> {
  return getUrl(path as '/v1/people', { query }) as string as ApiUrl<ListResult<P>>
}

// for the page of an item; onlyDeleted: only when it is deleted, which the api logs, and refuses without the permission
export function getItemUrl<P extends ItemPath>(path: P, id: string, onlyDeleted: boolean): ApiUrl<GetResult<P>> {
  return getUrl(path as '/v1/people/{id}', { path: { id }, query: onlyDeleted ? { Deleted: 'Only' } : undefined }) as string as ApiUrl<GetResult<P>>
}

function fillPath(path: string, values?: Record<string, string>): string {
  return path.replace(/\{(\w+)\}/g, (_, name: string) => encodeURIComponent(values![name]))
}

// the ETag is the one that changes of the item have to send back; none when the response has no ETag header
export function getApi<T>(url: ApiUrl<T>, signal?: AbortSignal): Promise<{ data: T; etag?: string }> {
  return send<T>(url, { signal })
}

export function postApi<P extends PathsWith<'post'>>(path: P, body: PostBody<P>): Promise<PostResult<P>> {
  return send<PostResult<P>>(path, {
    body: JSON.stringify(body),
    headers: { 'Content-Type': 'application/json', Prefer: 'return=representation' }, // some responses are empty without prefer
    method: 'POST',
  }).then((response) => response.data)
}

// what to add to and to remove from an item: the api saves everything, or nothing when the item isn't the one of the etag anymore (412)
export async function postChanges<P extends PathWithChanges>(path: P, parameters: PathOf<paths[P]['post']>, body: PostBody<P>, etag: string): Promise<void> {
  await send(fillPath(path, parameters), { body: JSON.stringify(body), headers: { 'Content-Type': 'application/json', 'If-Match': etag }, method: 'POST' })
}

// the etag is the one the changes are based on, as received (with its quotes); the result has the new one
export async function putApi<P extends PathsWith<'put'>>(
  path: P,
  parameters: PathParameters<P>,
  body: PutBody<P>,
  etag: string,
): Promise<{ data: PutResult<P>; etag?: string }> {
  return send<PutResult<P>>(fillPath(path, parameters as Record<string, string>), {
    body: JSON.stringify(body),
    headers: { 'Content-Type': 'application/json', 'If-Match': etag },
    method: 'PUT',
  })
}

// a put without an ETag, so the last one counts: for what only the user themselves can change, and for the mode of the system
export async function saveApi<P extends PathsWith<'put'>>(path: P, parameters: PathParameters<P>, body: PutBody<P>): Promise<void> {
  await send(fillPath(path, parameters as Record<string, string>), { body: JSON.stringify(body), headers: { 'Content-Type': 'application/json' }, method: 'PUT' })
}

// a put without a body and an ETag, which adds something; the api changes nothing when it is already there
export async function addApi<P extends PathsToAdd>(path: P, parameters: PathParameters<P>): Promise<void> {
  await send(fillPath(path, parameters as Record<string, string>), { method: 'PUT' })
}

export async function deleteApi<P extends PathsWith<'delete'>>(path: P, parameters: PathParameters<P>): Promise<void> {
  await send(fillPath(path, parameters as Record<string, string>), { method: 'DELETE' })
}

// the data is undefined when the response has no content (204); the etag when there is no ETag header
// throws an ApiError, or an AbortError when cancelled with the signal
async function send<T>(url: string, init: RequestInit): Promise<{ data: T; etag?: string }> {
  const request = ++requestCount
  let response: Response
  try {
    response = await fetch(`/api${url}`, init)
  } catch (error) {
    if (init.signal?.aborted) throw error
    throw new ApiError(0, { title: 'The server could not be reached' })
  }
  const problem = response.ok ? undefined : ((await response.json().catch(() => ({}))) as Problem)
  updateSystemMode(request, response, problem)
  if (problem) throw new ApiError(response.status, problem)
  const etag = response.headers.get('ETag') ?? undefined
  if (response.status === 204) return { data: undefined as T, etag }
  try {
    const data = (await response.json()) as T
    if (url === '/v1/system-status') updateSystemMode(request, response, undefined, (data as SystemStatus).mode)
    return { data, etag }
  } catch (error) {
    if (init.signal?.aborted) throw error
    throw new ApiError(0, { title: 'The answer of the server could not be read' }) // e.g. the connection was lost halfway; a change can have been saved
  }
}
