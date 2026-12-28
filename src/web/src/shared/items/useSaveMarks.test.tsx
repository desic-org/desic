import { act, renderHook } from '@testing-library/react'
import { describe, expect, it, vi } from 'vitest'
import { ApiError } from '../../api'
import { useMarks } from './useMarks'
import { useSaveMarks } from './useSaveMarks'

interface Loaded {
  data: { ids: string[]; name: string }
  etag?: string
}

const first = { ids: ['a'], name: 'Support' }
const initialProps: Loaded = { data: first, etag: '"1"' }

// one item with a list of ids, of which "b" is marked to be added; the pages have the tests with the api (UserAccess, RoleDetails)
function render(send: (etag: string) => Promise<void> = () => Promise.resolve()) {
  const reload = vi.fn()
  const view = renderHook(
    (loaded: Loaded) => {
      const marks = useMarks()
      const saving = useSaveMarks({
        clear: marks.clear,
        compare: (before, after) => ({
          changes: after.ids.filter((x) => !before.ids.includes(x)).map((x) => `${x} was added`),
          left: marks.keep(({ id }) => !after.ids.includes(id)),
        }),
        count: marks.count,
        getName: ({ name }) => name,
        loaded: { error: undefined, etag: undefined, ...loaded, reload },
        onSaved: () => {},
        send,
      })
      return { marks, saving }
    },
    { initialProps },
  )
  act(() => view.result.current.marks.add({ id: 'b' }))
  return { ...view, reload }
}

describe('useSaveMarks', () => {
  it('says what changed after every load that brings another ETag, not only after a refused save', () => {
    const { rerender, result } = render()

    rerender({ data: { ...first, ids: ['a', 'c'] }, etag: '"2"' })

    expect(result.current.saving.outcome).toEqual({ message: 'Someone else changed this in the meantime: c was added. Check your changes and save again.' })
    expect(result.current.marks.count).toBe(1)
  })

  it('says nothing after a load that brings the same', () => {
    const { rerender, result } = render()

    rerender({ data: { ...first }, etag: '"1"' })

    expect(result.current.saving.outcome).toBeUndefined()
    expect(result.current.marks.count).toBe(1)
  })

  it('also says something when a refused save is followed by the ETag of before, and then sends that one again', async () => {
    const send = vi.fn<(etag: string) => Promise<void>>().mockRejectedValueOnce(new ApiError(412, {})).mockResolvedValue()
    const { reload, rerender, result } = render(send)

    await act(() => result.current.saving.save())
    expect(reload).toHaveBeenCalledOnce()
    expect(result.current.saving.isBusy).toBe(true)
    rerender({ data: { ...first }, etag: '"1"' })

    expect(result.current.saving.outcome).toEqual({ message: 'Something was changed and changed back since you opened this page. Check your changes and save again.' })
    expect(result.current.saving.isBusy).toBe(false)
    await act(() => result.current.saving.save())
    expect(send.mock.calls).toEqual([['"1"'], ['"1"']])
    expect(result.current.saving.outcome).toBe('saved')
  })

  it('drops the marks for another name, also when the ETag stays the same', () => {
    const { rerender, result } = render()

    rerender({ data: { ...first, name: 'Owners' }, etag: '"1"' })

    expect(result.current.saving.outcome).toEqual({ message: 'Nothing was saved, and your changes are gone: “Support” is now called “Owners”.' })
    expect(result.current.marks.count).toBe(0)
  })

  it('can not save without an ETag', async () => {
    const send = vi.fn(() => Promise.resolve())
    const { rerender, result } = render(send)

    rerender({ data: first, etag: undefined })
    await act(() => result.current.saving.save())

    expect(result.current.saving.canSave).toBe(false)
    expect(send).not.toHaveBeenCalled()
  })
})
