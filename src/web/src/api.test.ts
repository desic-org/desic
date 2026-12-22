import { http, HttpResponse } from 'msw'
import { describe, expect, it } from 'vitest'
import { deleteApi, getApi, getItemUrl, getUrl, postApi, putApi } from './api'
import { server } from './test/server'

describe('getUrl', () => {
  it('adds the parameters', () => {
    expect(getUrl('/v1/me')).toBe('/v1/me')
    expect(getUrl('/v1/iso3166-countries', { query: { Alpha2: undefined, NameContains: 'a&b', OrderBy: ['Name', 'Id'], StartIndex: 0 } })).toBe(
      '/v1/iso3166-countries?NameContains=a%26b&OrderBy=Name&OrderBy=Id&StartIndex=0',
    )
  })

  it('encodes values in the path, so that they can not lead to another path', () => {
    expect(getUrl('/v1/users/{id}/access', { path: { id: '../me?x=' } })).toBe('/v1/users/..%2Fme%3Fx%3D/access')
  })

  // verified by the build (tsc), the functions are never called
  it('only accepts what the api supports', () => {
    expect([
      // @ts-expect-error there is no such path
      () => getUrl('/v1/things'),
      // @ts-expect-error the id is missing
      () => getUrl('/v1/users/{id}'),
      // @ts-expect-error not a property to order by
      () => getUrl('/v1/iso3166-countries', { query: { OrderBy: ['Population'] } }),
      // @ts-expect-error the url has to come from getUrl, which knows the type of the response
      () => getApi('/v1/me'),
      // @ts-expect-error the body is incomplete
      () => postApi('/v1/me', {}),
      // @ts-expect-error the id is missing
      () => deleteApi('/v1/users/{id}', {}),
      // @ts-expect-error there is nothing to change at this path
      () => putApi('/v1/me', {}, {}, '"1"'),
      () => getItemUrl('/v1/roles/{id}', '1', true),
      // @ts-expect-error a list, not a single item
      () => getItemUrl('/v1/people', '1', true),
      // @ts-expect-error a single item without the option for deleted ones
      () => getItemUrl('/v1/me/person', '1', true),
    ]).toHaveLength(10)
  })
})

describe('getApi', () => {
  it('returns the body of the response', async () => {
    server.use(http.get('/api/v1/me', () => HttpResponse.json({ id: '1' })))

    await expect(getApi(getUrl('/v1/me'))).resolves.toEqual({ data: { id: '1' }, etag: undefined })
  })

  it('returns the ETag header, or none', async () => {
    server.use(
      http.get('/api/v1/me', () => HttpResponse.json({ id: '1' }, { headers: { ETag: '"abc"' } })),
      http.get('/api/v1/me/person', () => HttpResponse.json({ id: '2' })),
    )

    await expect(getApi(getUrl('/v1/me'))).resolves.toEqual({ data: { id: '1' }, etag: '"abc"' })
    await expect(getApi(getUrl('/v1/me/person'))).resolves.toEqual({ data: { id: '2' }, etag: undefined })
  })

  it.each([
    { name: 'validation errors', problem: { errors: { Code: ['Too long.'], Name: ['Required.', 'Too short.'] }, title: 'Invalid' }, message: 'Too long. Required. Too short.' },
    { name: 'the detail', problem: { detail: 'It is in use', title: 'Conflict' }, message: 'It is in use' },
    { name: 'the title', problem: { title: 'Conflict' }, message: 'Conflict' },
    { name: 'the status', problem: {}, message: 'The request failed (409)' },
  ])('uses $name as the error message', async ({ problem, message }) => {
    server.use(http.get('/api/v1/me', () => HttpResponse.json({ ...problem, type: 'urn:test' }, { status: 409 })))

    await expect(getApi(getUrl('/v1/me'))).rejects.toMatchObject({ message, status: 409, type: 'urn:test' })
  })

  it('handles error responses that are not json', async () => {
    server.use(http.get('/api/v1/me', () => HttpResponse.html('<h1>Bad gateway</h1>', { status: 502 })))

    await expect(getApi(getUrl('/v1/me'))).rejects.toMatchObject({ message: 'The request failed (502)', status: 502 })
  })

  it('has status 0 when there is no response', async () => {
    server.use(http.get('/api/v1/me', () => HttpResponse.error()))

    await expect(getApi(getUrl('/v1/me'))).rejects.toMatchObject({ message: 'The server could not be reached', status: 0 })
  })

  it('throws an AbortError when cancelled', async () => {
    server.use(http.get('/api/v1/me', () => HttpResponse.json({})))
    const controller = new AbortController()

    const response = getApi(getUrl('/v1/me'), controller.signal)
    controller.abort()

    await expect(response).rejects.toMatchObject({ name: 'AbortError' })
  })
})

describe('postApi', () => {
  it('sends the body as json', async () => {
    server.use(
      http.post('/api/v1/roles', async ({ request }) =>
        HttpResponse.json({ body: await request.json(), contentType: request.headers.get('Content-Type') }, { status: 201 }),
      ),
    )

    await expect(postApi('/v1/roles', { name: 'New' })).resolves.toEqual({ body: { name: 'New' }, contentType: 'application/json' })
  })

  it('returns nothing when the response has no content', async () => {
    server.use(http.post('/api/v1/roles', () => new HttpResponse(null, { status: 204 })))

    await expect(postApi('/v1/roles', { name: 'New' })).resolves.toBeUndefined()
  })
})

describe('putApi', () => {
  it('sends the body and the ETag as received, and returns the new ETag', async () => {
    server.use(
      http.put('/api/v1/me/person', async ({ request }) =>
        request.headers.get('If-Match') === null
          ? HttpResponse.json({}, { status: 428 })
          : HttpResponse.json({ body: await request.json(), ifMatch: request.headers.get('If-Match') }, { headers: { ETag: '"new"' } }),
      ),
    )

    await expect(putApi('/v1/me/person', {}, { displayName: 'Ada' }, '"old"')).resolves.toEqual({
      data: { body: { displayName: 'Ada' }, ifMatch: '"old"' },
      etag: '"new"',
    })
  })

  it('has status 412 when the item was changed', async () => {
    server.use(http.put('/api/v1/me/person', () => HttpResponse.json({}, { status: 412 })))

    await expect(putApi('/v1/me/person', {}, { displayName: 'Ada' }, '"old"')).rejects.toMatchObject({ status: 412 })
  })

  it('has status 0 when there is no response', async () => {
    server.use(http.put('/api/v1/me/person', () => HttpResponse.error()))

    await expect(putApi('/v1/me/person', {}, { displayName: 'Ada' }, '"old"')).rejects.toMatchObject({ message: 'The server could not be reached', status: 0 })
  })

  it('has status 0 when the answer is cut off, so that a form can show it', async () => {
    server.use(http.put('/api/v1/me/person', () => new HttpResponse('{"displayName":"A', { headers: { 'Content-Type': 'application/json' } })))

    await expect(putApi('/v1/me/person', {}, { displayName: 'Ada' }, '"old"')).rejects.toMatchObject({ message: 'The answer of the server could not be read', status: 0 })
  })
})

describe('deleteApi', () => {
  it('sends a DELETE request to the path with the parameters', async () => {
    let deleted: string | undefined
    server.use(
      http.delete('/api/v1/users/:id', ({ params }) => {
        deleted = String(params.id)
        return new HttpResponse(null, { status: 204 })
      }),
    )

    await expect(deleteApi('/v1/users/{id}', { id: 'a/b' })).resolves.toBeUndefined()
    expect(deleted).toBe('a/b')
  })

  it('throws an ApiError when the request fails', async () => {
    server.use(http.delete('/api/v1/users/:id', () => HttpResponse.json({ title: 'Conflict' }, { status: 409 })))

    await expect(deleteApi('/v1/users/{id}', { id: '1' })).rejects.toMatchObject({ message: 'Conflict', status: 409 })
  })
})
