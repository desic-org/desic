import { renderHook } from '@testing-library/react'
import { http, HttpResponse } from 'msw'
import { describe, expect, it, vi } from 'vitest'
import { person } from '../../test/data'
import { server } from '../../test/server'
import { useItem } from './useItem'

// the rest is covered by the tests of UserDetails and PersonDetails
describe('useItem', () => {
  it.each([
    ['a deleted one', '1', ['1', '1?Deleted=Only', '2']],
    ['one that never existed', '3', ['3', '3?Deleted=Only', '2']],
  ])('asks for another item as usual after %s', async (_, first, expected) => {
    const asked: string[] = []
    server.use(
      http.get('/api/v1/people/:id', ({ params, request }) => {
        const { search } = new URL(request.url)
        asked.push(`${String(params.id)}${search}`)
        const isFound = params.id === (search ? '1' : '2') // 1 is deleted, and there is no 3
        return isFound ? HttpResponse.json({ ...person, id: params.id }) : HttpResponse.json({}, { status: 404 })
      }),
    )
    const { rerender, result } = renderHook(({ id }) => useItem('/v1/people/{id}', id, true), { initialProps: { id: first } })
    await vi.waitFor(() => expect(result.current.data ?? result.current.error).toBeDefined())

    rerender({ id: '2' })

    await vi.waitFor(() => expect(result.current.data?.id).toBe('2'))
    expect(asked).toEqual(expected)
  })
})
