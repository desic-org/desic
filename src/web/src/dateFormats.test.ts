import { afterEach, describe, expect, it, vi } from 'vitest'
import { createDateFormats } from './dateFormats'

describe('createDateFormats', () => {
  afterEach(() => {
    vi.restoreAllMocks()
  })

  it('says which time zone it uses: the one of the user, or the one of the browser when it does not know that one', () => {
    const browser = new Intl.DateTimeFormat().resolvedOptions().timeZone
    expect(['Asia/Tokyo', 'Secret/Zone', null].map((timeZone) => createDateFormats({ timeZone }).timeZone)).toEqual(['Asia/Tokyo', browser, browser])
  })

  it('says UTC when the browser does not know the time zone of the computer', () => {
    const options = { ...new Intl.DateTimeFormat().resolvedOptions(), timeZone: 'Etc/Unknown' }
    vi.spyOn(Intl.DateTimeFormat.prototype, 'resolvedOptions').mockReturnValue(options)
    expect(createDateFormats({}).timeZone).toBe('UTC')
  })
})
