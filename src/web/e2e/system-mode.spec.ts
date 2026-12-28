import { randomUUID } from 'node:crypto'
import type { Page } from '@playwright/test'
import { administrator, createLogin, register, signIn } from './keycloak.ts'
import { expect, expectAccessible, test } from './test.ts'

// the mode is the same for everyone, so this file has a project of its own in playwright.config.ts: after all other tests, and one test at a time

let administratorPage: Page // in another browser, with the page "System"

// first back to normal: a retry can start in the mode in which the test failed
test.beforeEach(async ({ browser }) => {
  administratorPage = await (await browser.newContext({ ignoreHTTPSErrors: true })).newPage()
  await signIn(administratorPage, administrator, '/system')
  await expect(administratorPage.getByRole('button', { name: 'Sign out' })).toBeVisible()
  const status = await administratorPage.evaluate(
    async () => (await fetch('/api/v1/system-status', { body: JSON.stringify({ mode: 'Normal' }), headers: { 'Content-Type': 'application/json' }, method: 'PUT' })).status,
  )
  expect(status).toBe(200)
  await administratorPage.reload()
  await expect(administratorPage.getByRole('combobox', { name: 'Mode' })).toHaveValue('Normal')
})

test.afterEach(() => administratorPage.context().close())

async function choose(mode: string, message = '') {
  await administratorPage.getByRole('combobox', { name: 'Mode' }).selectOption(mode)
  await administratorPage.getByLabel('Message').fill(message)
  await administratorPage.getByRole('button', { name: 'Save' }).click()
  await expect(administratorPage.getByRole('heading', { name: 'System' })).toBeFocused()
}

async function takeDown(message: string) {
  await administratorPage.getByRole('combobox', { name: 'Mode' }).selectOption('Down')
  await administratorPage.getByLabel('Message').fill(message)
  await administratorPage.getByRole('button', { name: 'Save' }).click()
  await administratorPage.getByRole('button', { name: 'Take down' }).click()
  await expect(administratorPage.getByRole('heading', { name: 'Down for maintenance' })).toBeVisible()
}

const getOverflow = (page: Page) => page.evaluate(() => document.documentElement.scrollWidth - document.documentElement.clientWidth)

test('an open form keeps what was typed while the system is read-only, and can be saved afterwards', async ({ page }) => {
  await signIn(page, administrator, '/people')
  await page.getByRole('link', { name: 'Add' }).click()
  const name = `Ada ${randomUUID()}`
  await page.getByLabel('Display name').fill(name)
  await page.getByLabel('Given name').fill('Ada')

  await choose('ReadOnly', 'The database is moved to another server until 15:00 UTC.')
  await expect(administratorPage.getByText(/^Read-only\..* until 15:00 UTC\.$/)).toBeVisible()
  await expect(administratorPage.getByText('Last changed')).toBeVisible()
  await expectAccessible(administratorPage)
  await page.getByRole('button', { name: 'Save' }).click()

  await expect(page.getByRole('alert')).toHaveText('Not saved: the site is read-only at the moment. What you typed stays here, so you can save it later.')
  await expect(page.getByText(/^Read-only\..* until 15:00 UTC\.$/)).toBeVisible()
  await expect(page.getByLabel('Display name')).toHaveValue(name)
  await expect(page.getByLabel('Given name')).toHaveValue('Ada')
  await expectAccessible(page)

  await choose('Normal')
  await page.getByRole('button', { name: 'Save' }).click()
  await expect(page.getByRole('heading', { name, level: 1 })).toBeVisible()
  await expect(page.getByText(/^Read-only\./)).toHaveCount(0)
})

test('while the system is read-only the lists have no buttons to change something, also with a long message on a phone', async ({ page }) => {
  await choose('ReadOnly', 'x'.repeat(500)) // the longest one that is possible, SystemStatus.MaxLengthMessage
  await signIn(page, administrator, '/people?nameContains=Contact+Person')

  await expect(page.getByRole('table').getByRole('link').first()).toBeVisible()
  await expect(page.getByRole('link', { name: 'Add' })).toHaveCount(0)
  for (const width of [1280, 360]) {
    await page.setViewportSize({ width, height: 720 })
    await expect(page.getByText(/^Read-only\..* x{500}$/)).toBeVisible()
    expect(await getOverflow(page), String(width)).toBe(0)
    await expectAccessible(page)
  }

  await choose('Normal')
  await page.getByRole('button', { name: 'Filter' }).first().click()
  await page.getByRole('searchbox', { name: 'Name contains' }).fill('Person')
  await page.keyboard.press('Enter')
  await expect(page.getByRole('link', { name: 'Add' })).toBeVisible() // the next answer says that it is normal again
})

test('preferences are still saved while the system is read-only', async ({ page, request }) => {
  await register(page, request)
  await choose('ReadOnly')

  await page.getByRole('link', { name: 'Profile' }).click()
  await expect(page.getByText(/^Read-only\./)).toBeVisible()
  await page.getByRole('link', { name: 'Preferences' }).click()
  const saved = page.waitForResponse((response) => response.request().method() === 'PUT')
  await page.getByLabel('Main color').selectOption('Teal')
  expect((await saved).status()).toBe(204)
  await page.reload()

  await expect(page.getByLabel('Main color')).toHaveValue('Teal')
})

test('someone new can register when the system is no longer read-only', async ({ page, request }) => {
  const username = await createLogin(request)
  await choose('ReadOnly')

  await signIn(page, username)
  await expect(page.getByText(/^You can't register at the moment/)).toBeVisible()
  await expectAccessible(page)
  await choose('Normal')
  await page.getByRole('button', { name: 'Try again' }).click()
  await page.getByLabel('Username').fill(username)
  await page.getByRole('button', { name: 'Register' }).click()

  await expect(page.getByRole('heading', { name: 'Hello End To End' })).toBeVisible()
})

test('an open form is still there after the site was down, and who may change the mode can end that in a new tab', async ({ page }) => {
  await signIn(page, administrator, '/people/new')
  const name = `Ada ${randomUUID()}`
  await page.getByLabel('Display name').fill(name)
  await takeDown('Until 15:00 UTC.')

  await page.getByRole('button', { name: 'Save' }).click()

  const heading = page.getByRole('heading', { name: 'Down for maintenance' })
  await expect(heading).toBeFocused()
  await expect(page).toHaveTitle('Down for maintenance - Desic')
  await expect(page.getByText('Until 15:00 UTC.')).toBeVisible()
  await expect(page.getByLabel('Display name')).toBeHidden()
  await expect(page.getByRole('link')).toHaveCount(0)
  for (const width of [1280, 360]) {
    await page.setViewportSize({ width, height: 720 })
    expect(await getOverflow(page), String(width)).toBe(0)
    await expectAccessible(page)
  }
  await page.getByRole('button', { name: 'Try again' }).click()
  await expect(heading).toBeVisible()

  // a new tab, by the user who took the site down
  const newTab = await administratorPage.context().newPage()
  await newTab.goto('/countries')
  await expect(newTab.getByRole('heading', { name: 'Down for maintenance' })).toBeVisible()
  await expect(newTab.getByText(/^What you didn't save yet/)).toHaveCount(0)
  await newTab.getByRole('button', { name: 'Change the mode' }).click()
  await expectAccessible(newTab)
  await newTab.getByRole('combobox', { name: 'Mode' }).selectOption('Normal')
  await newTab.getByRole('button', { name: 'Save' }).click()
  await expect(newTab.getByRole('table')).toBeVisible()
  await expect(newTab.getByRole('heading', { name: 'Countries' })).toBeFocused()

  await page.getByRole('button', { name: 'Try again' }).click()
  await expect(page.getByLabel('Display name')).toHaveValue(name)
  await expect(page).toHaveTitle('Add person - Desic')
  await expect(page.getByRole('alert')).toHaveText('Not saved: the site was down for maintenance. What you typed is still here.')
  await page.getByRole('button', { name: 'Save' }).click()
  await expect(page.getByRole('heading', { name, level: 1 })).toBeVisible()
})

test('someone new sees the message while the site is down, and can not change the mode', async ({ page, request }) => {
  const username = await createLogin(request)
  await takeDown('Until 15:00 UTC.')

  await signIn(page, username)

  await expect(page.getByRole('heading', { name: 'Down for maintenance' })).toBeVisible()
  await expect(page.getByText('Until 15:00 UTC.')).toBeVisible()
  await expect(page.getByRole('button', { name: 'Change the mode' })).toHaveCount(0)
  await administratorPage.getByRole('button', { name: 'Change the mode' }).click()
  await administratorPage.getByRole('combobox', { name: 'Mode' }).selectOption('Normal')
  await administratorPage.getByRole('button', { name: 'Save' }).click()
  await expect(administratorPage.getByRole('heading', { name: 'System' })).toBeFocused()
  await page.getByRole('button', { name: 'Try again' }).click()
  await expect(page.getByRole('heading', { name: 'Register' })).toBeVisible()
})
