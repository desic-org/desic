import type { Page } from '@playwright/test'
import { administrator, register, signIn } from './keycloak.ts'
import { expect, expectAccessible, test } from './test.ts'

// the tests share the administrator, so only save preferences as a new user: otherwise the other tests see them too

// the attributes of <html>, and what the stylesheet makes of them
const getLook = (page: Page) =>
  page.evaluate(() => {
    const { backgroundColor, colorScheme } = getComputedStyle(document.documentElement)
    return { ...document.documentElement.dataset, backgroundColor, colorScheme }
  })
const dark = { backgroundColor: 'rgb(22, 23, 29)', colorScheme: 'dark', mainColor: 'teal', theme: 'dark' }

test('the chosen theme and main color are there from the first moment, and in another browser', async ({ browser, page, request }) => {
  await page.emulateMedia({ colorScheme: 'light' })
  const { username } = await register(page, request)
  await page.getByRole('link', { name: 'Profile' }).click()
  await page.getByRole('link', { name: 'Preferences' }).click()
  const saved = page.waitForResponse((response) => response.request().method() === 'PUT' && response.request().postData()!.includes('Teal'))
  await page.getByLabel('Theme').selectOption('Dark')
  await page.getByLabel('Main color').selectOption('Teal')
  expect((await saved).status()).toBe(204)
  expect(await getLook(page)).toEqual(dark)
  await expectAccessible(page)
  await page.emulateMedia({ colorScheme: 'light' })

  // while the api doesn't answer, the look comes from what the browser remembers
  let answer = () => {}
  await page.route('**/api/v1/me', async (route) => {
    await new Promise<void>((resolve) => (answer = resolve))
    await route.continue()
  })
  await page.addInitScript(() => {
    new PerformanceObserver(() => {
      if (!('firstBackground' in window)) Object.assign(window, { firstBackground: getComputedStyle(document.documentElement).backgroundColor })
    }).observe({ buffered: true, type: 'paint' })
  })
  await page.reload()
  await expect(page.getByText('Loading...')).toBeVisible()
  expect(await getLook(page)).toEqual(dark)
  await expect.poll(() => page.evaluate(() => (window as { firstBackground?: string }).firstBackground)).toBe(dark.backgroundColor)
  answer()
  await expect(page.getByRole('heading', { name: 'Preferences' })).toBeVisible()
  await page.unroute('**/api/v1/me')

  // the page to sign in keeps it
  await page.getByRole('button', { name: 'Sign out' }).click()
  await expect(page.getByRole('link', { name: 'Sign in' })).toBeVisible()
  expect(await getLook(page)).toEqual(dark)

  const otherBrowser = await browser.newContext({ colorScheme: 'light', ignoreHTTPSErrors: true })
  const otherPage = await otherBrowser.newPage()
  await signIn(otherPage, username, '/profile/preferences')
  await expect(otherPage.getByLabel('Theme')).toHaveValue('Dark')
  await expect(otherPage.getByLabel('Main color')).toHaveValue('Teal')
  expect(await getLook(otherPage)).toEqual(dark)
  await otherPage.getByRole('button', { name: 'Reset all preferences' }).click()
  await otherPage.getByRole('button', { name: 'Reset', exact: true }).click()
  await expect(otherPage.getByLabel('Theme')).toHaveValue('System')
  expect(await getLook(otherPage)).toEqual({ backgroundColor: 'rgb(255, 255, 255)', colorScheme: 'light dark' })
  expect(await otherPage.evaluate(() => ({ ...localStorage }))).toEqual({})
  await otherBrowser.close()
})

test('the columns and the number of items that were chosen for a list are there in another browser too, and a link to a page shows everyone the same items', async ({ browser, page, request }) => {
  const { id, username } = await register(page, request)
  const administratorBrowser = await browser.newContext({ ignoreHTTPSErrors: true })
  const administratorPage = await administratorBrowser.newPage()
  await signIn(administratorPage, administrator)
  await expect(administratorPage.getByRole('navigation', { name: 'Main' })).toBeVisible() // signed in
  expect(await administratorPage.evaluate(async (id) => (await fetch(`/api/v1/users/${id}/permissions/countries.read`, { method: 'PUT' })).status, id)).toBe(204)
  await administratorBrowser.close()

  await page.goto('/countries')
  await expect(page.getByText(/^1-10 of /)).toBeVisible()
  const saved = page.waitForResponse((response) => response.request().method() === 'PUT' && response.request().postData()!.includes('Alpha-3'))
  await page.getByRole('combobox', { name: 'Per page' }).selectOption('50')
  await expect(page.getByText(/^1-50 of /)).toBeVisible()
  await expect(page).toHaveURL(/\/countries$/)
  await page.getByRole('button', { name: 'Columns' }).click()
  await page.getByRole('checkbox', { name: 'Created by' }).check()
  await page.getByRole('checkbox', { name: 'Alpha-3' }).uncheck()
  await expectAccessible(page)
  expect((await saved).status()).toBe(204)
  const headers = ['Name', 'Alpha-2', 'Number', 'Created by']
  await expect(page.getByRole('columnheader')).toHaveText(headers.map((x) => new RegExp(`^${x}`)))

  const otherBrowser = await browser.newContext({ ignoreHTTPSErrors: true })
  const otherPage = await otherBrowser.newPage()
  await signIn(otherPage, username)
  await otherPage.getByRole('navigation', { name: 'Main' }).getByRole('link', { name: 'Countries' }).click()
  await expect(otherPage.getByText(/^1-50 of /)).toBeVisible()
  await expect(otherPage.getByRole('columnheader')).toHaveText(headers.map((x) => new RegExp(`^${x}`)))
  await otherPage.goto('/countries?page=3')
  await expect(otherPage.getByText(/^21-30 of /)).toBeVisible()
  await otherBrowser.close()
})

test('every main color is easy to read, also in marks and buttons', async ({ page }) => {
  await signIn(page, administrator, '/people?nameContains=a') // a list with links and a badge
  await expect(page.getByRole('button', { name: 'Remove filter Name contains: a' })).toBeVisible()
  await expect(page.getByRole('table').getByRole('link').first()).toBeVisible()

  const colors = new Set<string>()
  for (const address of [undefined, '/people/new']) {
    if (address) await page.goto(address)
    await expect(page.getByRole('heading', { level: 1 })).toBeVisible()
    for (const mainColor of ['purple', 'teal', 'green']) {
      await page.evaluate((x) => (document.documentElement.dataset.mainColor = x), mainColor) // only here, nothing is saved
      await expectAccessible(page)
      colors.add(await page.getByRole('main').getByRole('link').last().evaluate((link) => getComputedStyle(link).color))
    }
  }
  expect(colors.size).toBe(3) // so the colors were really there
})

test('the site also works in a browser that refuses to store anything', async ({ page }) => {
  await page.addInitScript(() =>
    Object.defineProperty(window, 'localStorage', {
      get() {
        throw new DOMException('Denied', 'SecurityError')
      },
    }),
  )

  await page.goto('/')

  await expect(page.getByRole('link', { name: 'Sign in' })).toBeVisible() // an unhandled error fails the test, see test.ts
})
