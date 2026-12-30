import { administrator, createLogin, signIn } from './keycloak.ts'
import { expect, expectAccessible, test } from './test.ts'

test('someone new can sign in and register', async ({ page, request }) => {
  const username = await createLogin(request)

  await signIn(page, username)
  await expect(page.getByRole('heading', { name: 'Register' })).toBeVisible()
  await expect(page.getByLabel('Username')).toHaveValue(username) // the suggestion, from the preferred_username of the token
  await expectAccessible(page)

  await page.getByRole('button', { name: 'Register' }).click()
  await expect(page.getByRole('heading', { name: 'Hello End To End' })).toBeVisible()
  expect(await page.evaluate(async () => ((await (await fetch('/api/v1/me')).json()) as { username: string }).username)).toBe(username)
  await expect(page.getByText("You don't have access to any pages yet. Ask an administrator.")).toBeVisible()
  await expect(page.getByRole('navigation', { name: 'Main' })).toBeHidden()
  await expectAccessible(page)

  await page.reload()
  await expect(page.getByRole('heading', { name: 'Hello End To End' })).toBeVisible()

  await page.goto('/countries')
  await expect(page.getByRole('heading', { name: 'No access' })).toBeVisible()
  await expect(page.getByText('You need the permission countries.read to see this page.')).toBeVisible()
  await expectAccessible(page)
})

test.describe('with a browser in another language and time zone', () => {
  test.use({ locale: 'nl-NL', timezoneId: 'Asia/Kolkata' })

  test('registering saves its locale and time zone', async ({ page, request }) => {
    const username = await createLogin(request)
    await signIn(page, username)
    await page.getByLabel('Username').fill(username)
    await page.getByRole('button', { name: 'Register' }).click()

    await page.getByRole('link', { name: 'Profile' }).click()
    await expect(page.getByRole('definition').filter({ hasText: 'Dutch (Netherlands)' })).toBeVisible()
    await expect(page.getByRole('definition').filter({ hasText: /^Asia\/(Calcutta|Kolkata)$/ })).toBeVisible() // Chromium still uses the old name
  })
})

test('a username that is taken is rejected', async ({ page, request }) => {
  await signIn(page, await createLogin(request))
  const registrations: string[] = []
  page.on('request', (sent) => {
    if (sent.method() === 'POST' && sent.url().endsWith('/api/v1/me')) registrations.push(sent.url())
  })

  await page.getByLabel('Username').fill('ab')
  await page.getByRole('button', { name: 'Register' }).click()
  await expect(page.getByRole('alert')).toHaveText('Username must have at least 5 characters')
  expect(registrations).toEqual([])

  await page.getByLabel('Username').fill(administrator)
  await page.getByRole('button', { name: 'Register' }).click()

  await expect(page.getByLabel('Username')).toHaveAccessibleDescription(`At least 5 characters: letters, digits, and . _ - between them A user with username '${administrator}' already exists`)
  await expect(page.getByLabel('Username')).toBeFocused()
  await expectAccessible(page)
})

test('signing out also signs out at the identity provider', async ({ page }) => {
  await signIn(page, administrator)

  await page.getByRole('button', { name: 'Sign out' }).click()
  await expect(page.getByRole('link', { name: 'Sign in' })).toBeVisible()
  await expectAccessible(page)
  expect((await page.request.get('/api/v1/me')).status()).toBe(401)

  await page.getByRole('link', { name: 'Sign in' }).click()
  await expect(page.getByLabel('Password', { exact: true })).toBeVisible() // asks again
})

test('scripts can not read the session', async ({ context, page }) => {
  await signIn(page, administrator)
  await expect(page.getByRole('button', { name: 'Sign out' })).toBeVisible()

  const cookies = (await context.cookies()).filter((cookie) => cookie.name.startsWith('__Host-desic'))
  expect(cookies).not.toHaveLength(0)
  for (const cookie of cookies) expect(cookie).toMatchObject({ httpOnly: true, sameSite: 'Strict', secure: true })
  expect(await page.evaluate(() => document.cookie + JSON.stringify({ ...localStorage, ...sessionStorage }))).toBe('{}')
})

test('signing in returns to the page that was opened', async ({ page }) => {
  await signIn(page, administrator, '/countries?x=1')

  await expect(page).toHaveURL(/\/countries\?x=1$/)
  await expect(page.getByRole('heading', { name: 'Countries', level: 1 })).toBeVisible()
  await expect(page.getByRole('row', { name: 'Afghanistan AF AFG 004' })).toBeVisible()
})
