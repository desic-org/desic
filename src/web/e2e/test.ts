import { AxeBuilder } from '@axe-core/playwright'
import { test as base, expect, type Page } from '@playwright/test'

export { expect }

// every test also fails if the frontend has an unhandled error, or needs something that the Content-Security-Policy blocks
export const test = base.extend<{ noErrors: void }>({
  noErrors: [
    async ({ page }, runTest) => {
      const errors: string[] = []
      page.on('pageerror', (error) => errors.push(error.message))
      page.on('console', (message) => {
        if (message.text().includes('Content Security Policy')) errors.push(message.text())
      })
      await runTest()
      expect(errors).toEqual([])
    },
    { auto: true },
  ],
})

// the site has no page to add a user, so it asks the api as the signed-in user; returns the ids of the user and their person
export async function createUser(page: Page, username: string): Promise<{ id: string; personId: string }> {
  const response = await page.evaluate(async (username) => {
    const response = await fetch('/api/v1/users', { body: JSON.stringify({ username }), headers: { 'Content-Type': 'application/json', Prefer: 'return=representation' }, method: 'POST' })
    return { status: response.status, text: await response.text() }
  }, username)
  expect(response.status, response.text).toBe(201)
  return JSON.parse(response.text) as { id: string; personId: string }
}

export async function expectAccessible(page: Page) {
  for (const colorScheme of ['light', 'dark'] as const) {
    await page.emulateMedia({ colorScheme })
    const { violations } = await new AxeBuilder({ page }).analyze()
    expect(violations, colorScheme).toEqual([])
  }
}
