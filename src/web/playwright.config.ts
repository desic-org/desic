import { randomUUID } from 'node:crypto'
import { defineConfig, devices } from '@playwright/test'
import { bffPort } from './e2e/run.ts'

// for the users and the administrator of keycloak, only used for this run; the processes that run the tests get the same value
process.env.E2E_PASSWORD ??= randomUUID()

// one browser per run; not webkit (yet), because some tests don't work there, see e2e/README.md
const browsers = { chromium: devices['Desktop Chrome'], firefox: devices['Desktop Firefox'] }
const browser = process.env.E2E_BROWSER || 'chromium'
if (!Object.hasOwn(browsers, browser)) throw new Error(`E2E_BROWSER is ${browser}, but has to be one of: ${Object.keys(browsers).join(', ')}`)
const use = browsers[browser as keyof typeof browsers]

const address = `https://localhost:${bffPort}` // the bff

export default defineConfig({
  testDir: './e2e',
  globalTeardown: './e2e/stop-app.ts',
  fullyParallel: true,
  // so that runs of several checkouts at the same time stay within the limits; more workers hardly make a single run faster
  workers: 2,
  timeout: 60_000,
  forbidOnly: !!process.env.CI,
  retries: process.env.CI ? 2 : 0,
  reporter: [['list'], ['html', { open: 'never' }]],
  use: {
    baseURL: address,
    ignoreHTTPSErrors: true, // the development certificate isn't trusted everywhere
    trace: 'retain-on-failure',
  },
  projects: [
    { name: browser, testIgnore: 'system-mode.spec.ts', use },
    // alone and after all others, which fail while the system isn't in its normal mode; it is skipped when one of them fails
    { name: 'system-mode', dependencies: [browser], fullyParallel: false, testMatch: 'system-mode.spec.ts', use },
  ],
  webServer: {
    command: 'npm run build && node e2e/start-app.ts',
    url: `${address}/v1/healthz/ready`,
    ignoreHTTPSErrors: true,
    reuseExistingServer: false, // it would have another password and the development database
    stdout: process.env.CI ? 'pipe' : 'ignore', // otherwise there's nothing to look at if the application doesn't start
    timeout: 5 * 60_000, // the first time it has to download keycloak
  },
})
