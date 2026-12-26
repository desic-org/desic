import { act, renderHook } from '@testing-library/react'
import { http, HttpResponse } from 'msw'
import { afterEach, describe, expect, it } from 'vitest'
import { getApi, getUrl, problemTypes } from '../api'
import { userWithPermission } from '../test/data'
import { server } from '../test/server'
import { startSystem } from '../test/systemMode'
import { useSystemMode, withoutChanges } from './systemMode'

describe('useSystemMode', () => {
  afterEach(() => startSystem()) // normal again

  it.each([
    [200, 'ReadOnly', {}, 'ReadOnly'],
    [404, 'ReadOnly', {}, 'ReadOnly'], // errors have it too
    [200, undefined, {}, 'Normal'], // the same as before
    [503, 'Down', { type: problemTypes.down }, 'Down'],
    [503, undefined, { type: problemTypes.down }, 'Down'], // something between the site and the api can remove the header
    [503, undefined, {}, 'Normal'], // e.g. of a gateway
  ])('knows the mode after an answer with status %i, the header %s and %j', async (status, header, body, expected) => {
    await startSystem()
    const { result } = renderHook(useSystemMode)
    server.use(http.get('/api/v1/me', () => HttpResponse.json(body, { headers: header ? { 'System-Mode': header } : undefined, status })))

    await act(() => getApi(getUrl('/v1/me')).catch(() => {}))

    expect(result.current).toBe(expected)
  })

  it('is normal after an answer without a session, which never tells the mode, so that signing in is possible', async () => {
    await startSystem()
    const { result } = renderHook(useSystemMode)
    server.use(http.get('/api/v1/me', () => HttpResponse.json({}, { headers: { 'System-Mode': 'Down' }, status: 503 }), { once: true }))
    await act(() => getApi(getUrl('/v1/me')).catch(() => {}))
    expect(result.current).toBe('Down')
    server.use(http.get('/api/v1/me', () => HttpResponse.json({}, { status: 401 })))

    await act(() => getApi(getUrl('/v1/me')).catch(() => {}))

    expect(result.current).toBe('Normal')
  })
})

describe('withoutChanges', () => {
  it('only keeps the permissions to look at something, and the one to switch back', () => {
    const permissions = ['people.create', 'people.read', 'people.read-contact-details', 'people.read-deleted', 'roles.manage', 'system.manage-mode', 'users.manage-access', 'users.read-access', 'users.update']

    expect(withoutChanges({ ...userWithPermission, permissions })).toEqual({
      ...userWithPermission,
      permissions: ['people.read', 'people.read-contact-details', 'people.read-deleted', 'system.manage-mode', 'users.read-access'],
    })
  })
})
