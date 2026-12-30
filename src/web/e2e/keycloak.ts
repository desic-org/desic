import { randomUUID } from 'node:crypto'
import { expect, type APIRequestContext, type Page } from '@playwright/test'
import { keycloakPort } from './run.ts'

const address = `https://localhost:${keycloakPort}`
const password = process.env.E2E_PASSWORD!

export const administrator = 'developer' // from desic-realm.json, has every permission

// someone who hasn't registered yet; a login can only register once, so each test needs its own
export async function createLogin(request: APIRequestContext): Promise<string> {
  const tokenResponse = await request.post(`${address}/realms/master/protocol/openid-connect/token`, {
    form: { client_id: 'admin-cli', grant_type: 'password', password, username: 'admin' },
  })
  await expect(tokenResponse).toBeOK()
  const { access_token: token } = (await tokenResponse.json()) as { access_token: string }

  const username = `e2e-${randomUUID()}`
  const userResponse = await request.post(`${address}/admin/realms/desic/users`, {
    data: {
      credentials: [{ temporary: false, type: 'password', value: password }],
      email: `mail-${randomUUID()}@desic.test`, // another name than the username, so that a test can tell which of the two the site suggests
      emailVerified: true,
      enabled: true,
      firstName: 'End',
      lastName: 'To End',
      username,
    },
    headers: { Authorization: `Bearer ${token}` },
  })
  await expect(userResponse).toBeOK()
  return username
}

// signs in as someone new, and registers them with the username of their login; returns their id
export async function register(page: Page, request: APIRequestContext): Promise<{ id: string; username: string }> {
  const username = await createLogin(request)
  await signIn(page, username)
  await page.getByLabel('Username').fill(username)
  await page.getByRole('button', { name: 'Register' }).click()
  await expect(page.getByRole('heading', { name: 'Hello End To End' })).toBeVisible()
  const { id } = await page.evaluate(async () => (await (await fetch('/api/v1/me')).json()) as { id: string })
  return { id, username }
}

export async function signIn(page: Page, username: string, address = '/') {
  await page.goto(address)
  await page.getByRole('link', { name: 'Sign in' }).click()
  await page.getByLabel('Username or email').fill(username)
  await page.getByLabel('Password', { exact: true }).fill(password)
  await page.getByRole('button', { name: 'Sign In' }).click()
}
