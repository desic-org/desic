import { act, renderHook, waitFor } from '@testing-library/react'
import { http, HttpResponse } from 'msw'
import { describe, expect, it } from 'vitest'
import { getUrl } from '../api'
import { getPeople, userWithPermission } from '../test/data'
import { server } from '../test/server'
import { useApi } from './useApi'

describe('useApi', () => {
  it('exposes the ETag of the response', async () => {
    server.use(http.get('/api/v1/me', () => HttpResponse.json({ id: '1' }, { headers: { ETag: '"1"' } })))

    const { result } = renderHook(() => useApi(getUrl('/v1/me')))

    await waitFor(() => expect(result.current.etag).toBe('"1"'))
  })

  it('says whether the data belongs to the url, or still to the previous one', async () => {
    server.use(http.get('/api/v1/people', ({ request }) => HttpResponse.json(getPeople(request, 1))))
    const { rerender, result } = renderHook(({ name }) => useApi(getUrl('/v1/people', { query: { Count: 1, NameContains: name } })), { initialProps: { name: 'a' } })
    expect(result.current.isCurrent).toBe(false)
    await waitFor(() => expect(result.current.isCurrent).toBe(true))
    const previous = result.current.data

    rerender({ name: 'b' })

    expect(result.current).toMatchObject({ data: previous, isCurrent: false })
    await waitFor(() => expect(result.current.isCurrent).toBe(true))
    expect(result.current.data).not.toBe(previous)
  })

  it('loads nothing without a url, until there is one', async () => {
    server.use(http.get('/api/v1/me', () => HttpResponse.json({ id: '1' })))
    const { rerender, result } = renderHook(({ url }) => useApi(url), { initialProps: { url: undefined as ReturnType<typeof getUrl<'/v1/me'>> | undefined } })
    await act(() => new Promise((resolve) => setTimeout(resolve, 50)))
    expect(result.current).toMatchObject({ isCurrent: true })
    expect(result.current.data).toBeUndefined()
    expect(result.current.error).toBeUndefined()

    rerender({ url: getUrl('/v1/me') })

    await waitFor(() => expect(result.current.data).toEqual({ id: '1' }))
  })

  // only a refusal because the system is down keeps it, see App.systemMode.test.tsx
  it('no longer has the data when loading it again fails, e.g. because it was deleted', async () => {
    server.use(http.get('/api/v1/me', () => HttpResponse.json({ id: '1' }, { headers: { ETag: '"1"' } })))
    const { result } = renderHook(() => useApi(getUrl('/v1/me')))
    await waitFor(() => expect(result.current.data).toEqual({ id: '1' }))
    server.use(http.get('/api/v1/me', () => HttpResponse.json({ title: 'Not found' }, { status: 404 })))

    act(() => result.current.reload())

    await waitFor(() => expect(result.current.error).toMatchObject({ status: 404 }))
    expect(result.current.data).toBeUndefined()
    expect(result.current.etag).toBeUndefined()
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

    act(() => result.current.set({ ...userWithPermission, id: 'new' }))
    answer()
    await new Promise((resolve) => setTimeout(resolve, 50))

    expect(result.current.data).toMatchObject({ id: 'new' })
    expect(result.current.isCurrent).toBe(true)
    expect(result.current.etag).toBeUndefined()
  })
})
