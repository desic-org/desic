import { administrator, signIn } from './keycloak.ts'
import { expect, expectAccessible, test } from './test.ts'

test('an administrator can open every page from the menu, a person and the profile', async ({ page }) => {
  await signIn(page, administrator)
  const menu = page.getByRole('navigation', { name: 'Main' })
  await expect(menu).toBeVisible()
  await expectAccessible(page)

  for (const name of ['Countries', 'People', 'Users']) {
    await menu.getByRole('link', { name }).click()
    await expect(page.getByRole('heading', { name, level: 1 })).toBeFocused()
    await expect(menu.getByRole('link', { name })).toHaveAttribute('aria-current', 'page')
    await expect(page.getByRole('table')).toBeVisible()
    await expectAccessible(page)
  }

  await menu.getByRole('link', { name: 'People' }).click()
  await page.getByRole('table').getByRole('link').first().click()
  await expect(page).toHaveURL(/\/people\/[0-9a-f-]+$/)
  await expect(page.getByRole('link', { name: 'Back to the list' })).toBeVisible()
  await expect(menu.getByRole('link', { name: 'People' })).toHaveAttribute('aria-current', 'page')
  await expectAccessible(page)

  await page.getByRole('link', { name: 'Profile' }).click()
  await expect(page.getByRole('heading', { name: 'Profile', level: 1 })).toBeFocused()
  await expect(page.getByRole('heading', { name: 'Account' })).toBeVisible()
  await expectAccessible(page)
})
