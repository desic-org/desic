import { act, renderHook, waitFor } from '@testing-library/react'
import { http, HttpResponse } from 'msw'
import { describe, expect, it } from 'vitest'
import { getUrl } from './api'
import { userWithPermission } from './test/data'
import { server } from './test/server'
import { useApi } from './useApi'

describe('useApi', () => {
  it('exposes the ETag of the response', async () => {
    server.use(http.get('/api/v1/me', () => HttpResponse.json({ id: '1' }, { headers: { ETag: '"1"' } })))

    const { result } = renderHook(() => useApi(getUrl('/v1/me')))

    await waitFor(() => expect(result.current.etag).toBe('"1"'))
  })

  it('keeps the value set after a change when a load that started earlier answers later', async () => {
    let answer = () => {}
    const waiting = new Promise<void>((resolve) => (answer = resolve))
    server.use(
      http.get('/api/v1/me', async () => {
        await waiting
        return HttpResponse.json({ id: 'old' }, { headers: { ETag: '"old"' } })
      }),
    )
    const { result } = renderHook(() => useApi(getUrl('/v1/me')))

    act(() => result.current.set({ ...userWithPermission, id: 'new' }, '"new"'))
    answer()
    await new Promise((resolve) => setTimeout(resolve, 50))

    expect(result.current.data).toMatchObject({ id: 'new' })
    expect(result.current.etag).toBe('"new"')
  })
})
