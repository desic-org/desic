import { render, screen } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import { http, HttpResponse } from 'msw'
import { describe, expect, it, vi } from 'vitest'
import { person } from '../test/data'
import { server } from '../test/server'
import { CreatePerson } from './CreatePerson'

describe('CreatePerson', () => {
  it('sends the values, reports the new person and closes the form with the focus on the button', async () => {
    const user = userEvent.setup()
    const onCreated = vi.fn()
    let body: unknown
    server.use(
      http.post('/api/v1/people', async ({ request }) => {
        body = await request.json()
        return HttpResponse.json({ ...person, id: '7' }, { status: 201 })
      }),
    )
    render(<CreatePerson onCreated={onCreated} />)

    expect(screen.queryByRole('form')).not.toBeInTheDocument()
    await user.click(screen.getByRole('button', { name: 'Add person' }))
    await user.type(screen.getByLabelText('Display name'), 'Grace Hopper')
    await user.click(screen.getByRole('button', { name: 'Save' }))

    expect(await screen.findByRole('button', { name: 'Add person' })).toHaveFocus()
    expect(onCreated).toHaveBeenCalledExactlyOnceWith('7')
    expect(body).toEqual({ displayName: 'Grace Hopper', familyName: null, givenName: null, locale: null, timeZone: null })
    expect(screen.queryByRole('form')).not.toBeInTheDocument()
  })

  it('closes the form without creating anything, with the focus on the button', async () => {
    const user = userEvent.setup()
    const onCreated = vi.fn()
    render(<CreatePerson onCreated={onCreated} />)

    await user.click(screen.getByRole('button', { name: 'Add person' }))
    await user.click(screen.getByRole('button', { name: 'Cancel' }))

    expect(screen.getByRole('button', { name: 'Add person' })).toHaveFocus()
    expect(onCreated).not.toHaveBeenCalled()
  })

  it('shows a rejected value at its field and keeps the form open', async () => {
    const user = userEvent.setup()
    const onCreated = vi.fn()
    server.use(http.post('/api/v1/people', () => HttpResponse.json({ errors: { Locale: ['Not a locale.'] } }, { status: 400 })))
    render(<CreatePerson onCreated={onCreated} />)

    await user.click(screen.getByRole('button', { name: 'Add person' }))
    await user.type(screen.getByLabelText('Locale'), 'xx')
    await user.click(screen.getByRole('button', { name: 'Save' }))

    expect(await screen.findByLabelText('Locale')).toHaveAccessibleDescription('Not a locale.')
    expect(screen.getByRole('form', { name: 'Add person' })).toBeInTheDocument()
    expect(onCreated).not.toHaveBeenCalled()
  })

  it('disables Save while saving, so that the person is created once', async () => {
    const user = userEvent.setup()
    let finish = () => {}
    const finished = new Promise<void>((resolve) => (finish = resolve))
    let posts = 0
    server.use(
      http.post('/api/v1/people', async () => {
        posts++
        await finished
        return HttpResponse.json({ ...person, id: '7' }, { status: 201 })
      }),
    )
    render(<CreatePerson onCreated={vi.fn()} />)

    await user.click(screen.getByRole('button', { name: 'Add person' }))
    await user.click(screen.getByRole('button', { name: 'Save' }))

    expect(await screen.findByRole('button', { name: 'Save' })).toBeDisabled()
    await user.click(screen.getByRole('button', { name: 'Save' }))
    finish()

    expect(await screen.findByRole('button', { name: 'Add person' })).toBeInTheDocument()
    expect(posts).toBe(1)
  })
})
