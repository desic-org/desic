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
