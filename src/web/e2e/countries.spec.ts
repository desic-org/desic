import { administrator, signIn } from './keycloak.ts'
import { expect, expectAccessible, test } from './test.ts'

test('a user with the permission can page through the countries', async ({ page }) => {
  await signIn(page, administrator)
  await page.getByRole('navigation', { name: 'Main' }).getByRole('link', { name: 'Countries' }).click()
  const pages = page.getByRole('navigation', { name: 'Pages of countries' })

  await expect(page.getByRole('row', { name: 'Afghanistan AF AFG 004' })).toBeVisible()
  await expectAccessible(page)

  await pages.getByRole('button', { name: 'Next' }).click()
  await expect(page.getByText(/^11-20 of \d+$/)).toBeVisible()
  await expect(page.getByRole('row', { name: 'Afghanistan' })).toBeHidden()

  await pages.getByRole('button', { name: 'Previous' }).click()
  await expect(page.getByRole('row', { name: 'Afghanistan' })).toBeVisible()
})

test('a country can be found by its code as it is shown', async ({ page }) => {
  await signIn(page, administrator)
  await page.getByRole('navigation', { name: 'Main' }).getByRole('link', { name: 'Countries' }).click()

  await page.getByRole('button', { name: 'Filter' }).click()
  await page.getByRole('combobox', { name: 'Filter by' }).selectOption('Alpha-2')
  await page.getByRole('searchbox', { name: 'Alpha-2' }).fill('NL')
  await page.getByRole('button', { name: 'Apply' }).click()

  await expect(page.getByText('1-1 of 1')).toBeVisible()
  await expect(page.getByRole('row', { name: /^Netherlands.* NL NLD 528$/ })).toBeVisible()
  await expect(page).toHaveURL(/\/countries\?alpha2=NL$/)
})

test('two fast clicks on Next move two pages, and the address keeps the page', async ({ page }) => {
  await signIn(page, administrator)
  await page.getByRole('navigation', { name: 'Main' }).getByRole('link', { name: 'Countries' }).click()
  const pages = page.getByRole('navigation', { name: 'Pages of countries' })
  await expect(page.getByRole('row', { name: 'Afghanistan AF AFG 004' })).toBeVisible()

  await pages.getByRole('button', { name: 'Next' }).dblclick()

  await expect(page.getByText(/^21-30 of \d+$/)).toBeVisible()
  await expect(page).toHaveURL(/\/countries\?page=3$/)
})

test('one click on Next works while the filter panel is open, also when the page is scrolled', async ({ page }) => {
  await page.setViewportSize({ width: 1280, height: 400 }) // not high enough for the list
  await signIn(page, administrator)
  await page.getByRole('navigation', { name: 'Main' }).getByRole('link', { name: 'Countries' }).click()
  const next = page.getByRole('navigation', { name: 'Pages of countries' }).getByRole('button', { name: 'Next' })
  await expect(page.getByRole('row', { name: 'Afghanistan AF AFG 004' })).toBeVisible()
  await page.getByRole('button', { name: 'Filter' }).click()
  await next.scrollIntoViewIfNeeded()
  expect(await page.evaluate(() => window.scrollY)).toBeGreaterThan(0)

  await next.click()

  await expect(page.getByText(/^11-20 of \d+$/)).toBeVisible()
  await expect(page.getByRole('search')).toBeHidden()
})
