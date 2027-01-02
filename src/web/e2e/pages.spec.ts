import { randomUUID } from 'node:crypto'
import type { Page } from '@playwright/test'
import { administrator, register, signIn } from './keycloak.ts'
import { createUser, expect, expectAccessible, test } from './test.ts'

test('an administrator can open every page from the menu, a person and the profile', async ({ page }) => {
  test.slow() // it checks every page, which takes much longer than the other tests
  await signIn(page, administrator)
  const menu = page.getByRole('navigation', { name: 'Main' })
  await expect(menu).toBeVisible()
  await expectAccessible(page)

  for (const name of ['Countries', 'Entity types', 'Labels', 'People', 'Processes', 'Users']) {
    await menu.getByRole('link', { name }).click()
    await expect(page.getByRole('heading', { name, level: 1 })).toBeFocused()
    await expect(menu.getByRole('link', { name })).toHaveAttribute('aria-current', 'page')
    await expect(page.getByRole('table')).toBeVisible()
    await expectAccessible(page)
  }

  await menu.getByRole('link', { name: 'Entity types' }).click()
  await page.getByRole('link', { name: 'Role', exact: true }).click()
  await expect(page.getByRole('heading', { name: 'Role', level: 1 })).toBeFocused()
  await expect(page.getByRole('button', { name: 'Copy id' })).toBeVisible()
  await expectAccessible(page)

  // whether it is a link depends on the key of the type that the api really returns
  await menu.getByRole('link', { name: 'Labels' }).click()
  await page.getByRole('table').getByRole('link', { name: 'System', exact: true }).click()
  await expect(page.getByRole('heading', { name: 'System', level: 1 })).toBeFocused()
  await expect(page).toHaveURL(/\/labels\/[0-9a-f-]+$/)
  await expectAccessible(page)

  // the page of a role leads to the process that created it, and the list starts with the newest one
  await menu.getByRole('link', { name: 'Roles' }).click()
  await page.getByRole('link', { name: 'Administrator', exact: true }).click()
  await page.getByRole('link', { name: /^Process Seed Application Database/ }).first().click()
  const heading = page.getByRole('heading', { name: /^Seed Application Database/, level: 1 })
  await expect(heading).toBeFocused()
  await expect(page).toHaveURL(/\/processes\/[0-9a-f-]+$/)
  await expect(page.getByText('Completed', { exact: true })).toBeVisible()
  await expectAccessible(page)
  const processName = (await heading.textContent())!
  await menu.getByRole('link', { name: 'Processes' }).click()
  await expect(page.getByRole('table', { name: 'Sorted by Started (descending)' }).getByRole('link', { name: processName })).toBeVisible()
  await expect(page).toHaveURL(/\/processes$/)
  await expectAccessible(page)

  await menu.getByRole('link', { name: 'System' }).click()
  await expect(page.getByRole('heading', { name: 'System', level: 1 })).toBeFocused()
  await expect(page.getByRole('combobox', { name: 'Mode' })).toHaveValue('Normal') // only system-mode.spec.ts changes it
  await expectAccessible(page)

  await menu.getByRole('link', { name: 'People' }).click()
  await page.getByRole('button', { name: 'Filter' }).click()
  await expect(page.getByRole('searchbox', { name: 'Name contains' })).toBeFocused()
  await expectAccessible(page)
  await page.keyboard.type('a')
  await page.keyboard.press('Enter')
  await expect(page.getByRole('button', { name: 'Filter, 1 active' })).toBeFocused()
  await expect(page).toHaveURL(/\/people\?nameContains=a$/)
  await expectAccessible(page)
  await page.getByRole('button', { name: 'Remove filter Name contains: a' }).click()
  await expect(page).toHaveURL(/\/people$/)

  await page.getByRole('link', { name: 'Add', exact: true }).click()
  await expect(page).toHaveURL(/\/people\/new$/)
  await expect(page.getByRole('heading', { name: 'Add person', level: 1 })).toBeFocused()
  await expectAccessible(page)
  await page.getByRole('button', { name: 'Save' }).click()
  await expect(page.getByLabel('Display name')).toBeFocused()
  await expect(page.getByLabel('Display name')).toHaveAccessibleDescription('Enter a display name') // the form's own message: Save did not reach the api
  const asterisk = (label: string) => page.getByText(label, { exact: true }).evaluate((element) => getComputedStyle(element, '::after').content)
  expect(await asterisk('Display name')).toContain('*')
  expect(await asterisk('Given name')).toBe('none')
  await expect(page).toHaveURL(/\/people\/new$/)
  await page.getByRole('button', { name: 'Cancel' }).click()
  await expect(page).toHaveURL(/\/people$/)
  await expect(page.getByRole('heading', { name: 'People', level: 1 })).toBeFocused()

  await page.goto('/people?nameContains=Contact+Person') // of the test data: another test can delete its own person at any moment
  await page.getByRole('table').getByRole('link').first().click()
  await expect(page).toHaveURL(/\/people\/[0-9a-f-]+$/)
  await expect(page.getByRole('navigation', { name: 'Breadcrumb' }).getByRole('link', { name: 'People' })).toBeVisible()
  await expect(menu.getByRole('link', { name: 'People' })).toHaveAttribute('aria-current', 'page')
  await expectAccessible(page)
  await openAndCancel(page, 'Edit', 'Edit person')
  await openAndCancel(page, 'Edit contact details', 'Edit contact details')

  await menu.getByRole('link', { name: 'Users' }).click()
  await page.getByRole('link', { name: administrator, exact: true }).click()
  await expect(page).toHaveURL(/\/users\/[0-9a-f-]+$/)
  await expect(page.getByText('Active', { exact: true })).toBeVisible()
  await expectAccessible(page)

  await page.getByRole('link', { name: 'Profile' }).click()
  await expect(page.getByRole('heading', { name: 'Profile', level: 1 })).toBeFocused()
  await expect(page.getByRole('definition').filter({ hasText: new RegExp(`^${administrator}$`) })).toBeVisible()
  await expect(page.getByRole('link', { name: 'Edit contact details' })).toBeVisible() // the details are loaded after the rest
  await expectAccessible(page)
  await openAndCancel(page, 'Edit', 'Edit your details')
  await openAndCancel(page, 'Edit contact details', 'Edit your contact details')
  await page.getByRole('link', { name: 'Preferences' }).click()
  await expect(page).toHaveURL(/\/profile\/preferences$/)
  await expect(page.getByRole('heading', { name: 'Preferences', level: 1 })).toBeFocused()
  await expectAccessible(page)
})

test('someone without any permission can open their own access from the profile', async ({ page, request }) => {
  await register(page, request)

  await page.getByRole('link', { name: 'Profile' }).click()
  await page.getByRole('link', { name: 'Access', exact: true }).click()
  await expect(page.getByRole('heading', { name: 'Your access', level: 1 })).toBeFocused()
  await expect(page.getByText('None', { exact: true })).toHaveCount(2)
  await expectAccessible(page)
})

test('a person leads to who created them, and to their own user, also after that user was deleted', async ({ browserName, context, page }) => {
  await signIn(page, administrator)
  await expect(page.getByRole('navigation', { name: 'Main' })).toBeVisible() // signed in
  const username = `e2e-${randomUUID()}`
  const { id, personId } = await createUser(page, username)
  await page.goto(`/people/${personId}`)

  // only a real browser can refuse to copy; Chromium does in these tests unless it is allowed, and the others allow it after a click, but don't know these permissions
  const isChromium = browserName === 'chromium'
  if (isChromium) await context.grantPermissions(['clipboard-read', 'clipboard-write'])
  await page.getByRole('button', { name: 'Copy id' }).click()
  await expect(page.getByText('Copied', { exact: true })).toBeAttached()
  if (isChromium) expect(await page.evaluate(() => navigator.clipboard.readText())).toBe(personId)

  // whether it is a link depends on the key of the type that the api really returns
  await page.getByRole('link', { name: /^User / }).first().press('Enter')
  await expect(page).toHaveURL(/\/users\/[0-9a-f-]+$/)
  await expect(page.getByText('Active', { exact: true })).toBeVisible()
  await expect(page.getByRole('heading', { level: 1 })).toBeFocused()
  await expect(page).not.toHaveURL(new RegExp(id))

  await page.goBack()
  await expect(page.getByRole('heading', { name: 'Unnamed person', level: 1 })).toBeFocused()
  await page.getByRole('link', { name: 'View user' }).click()
  await expect(page.getByRole('heading', { name: username, level: 1 })).toBeFocused()

  expect(await page.evaluate(async (id) => (await fetch(`/api/v1/users/${id}`, { method: 'DELETE' })).status, id)).toBe(204)
  await page.reload()
  await expect(page.getByText(/^Deleted on/)).toBeVisible()
  await expect(page.getByRole('heading', { name: username, level: 1 })).toBeVisible()
  await expectAccessible(page)

  // the person is deleted together with the user
  await page.getByRole('link', { name: 'View person' }).click()
  await expect(page.getByRole('heading', { name: 'Unnamed person', level: 1 })).toBeFocused()
  await expect(page.getByText(/^Deleted on/)).toBeVisible()
  await expect(page.getByRole('link', { name: 'Edit' })).toHaveCount(0)
  await expectAccessible(page)

  // the list only has them after choosing it, and is still the same after going back from one of them
  await page.goto(`/users?usernameContains=${username}`)
  await expect(page.getByText('No users match your filters')).toBeVisible()
  await page.getByRole('button', { name: /^Filter/ }).click()
  await page.getByRole('combobox', { name: 'Filter by' }).selectOption('Deleted')
  await page.getByRole('combobox', { name: 'Deleted', exact: true }).selectOption('Included')
  await expectAccessible(page)
  await page.getByRole('button', { name: 'Apply' }).click()
  await page.getByRole('button', { name: 'Deleted', exact: true }).click()
  await expect(page.getByRole('table', { name: /^Sorted by Deleted/ })).toBeVisible()
  await expect(page.getByRole('row', { name: username }).getByRole('time')).toHaveCount(3) // created, modified and deleted
  const address = page.url()
  await page.getByRole('link', { name: username }).click()
  await expect(page.getByText(/^Deleted on/)).toBeVisible()
  await page.goBack()
  await expect(page).toHaveURL(address)
  await expect(page.getByRole('link', { name: username })).toBeVisible()

  // the api refuses a date without the option, so the list has to send it along; two days before now: another test changes the time zone of this user
  await page.goto(`/users?usernameContains=${username}&deletedOnMin=${new Date(Date.now() - 2 * 24 * 60 * 60_000).toISOString().slice(0, 10)}`)
  await expect(page.getByRole('link', { name: username })).toBeVisible()
})

test('people are found by the day they were created, typed with the keyboard', async ({ page }) => {
  await signIn(page, administrator)
  await expect(page.getByRole('navigation', { name: 'Main' })).toBeVisible() // signed in
  const name = `Created today ${randomUUID()}`
  await page.goto('/people/new')
  await page.getByLabel('Display name').fill(name)
  await page.getByRole('button', { name: 'Save' }).click()
  await expect(page.getByRole('heading', { name, level: 1 })).toBeVisible()

  // two days before and after now: another test changes the time zone of this user
  const days = (count: number) => new Date(Date.now() + count * 24 * 60 * 60_000).toISOString().slice(0, 10)
  const [from, until] = [days(-2), days(2)]
  const typeDay = async (filter: string, day: string) => {
    await page.getByRole('button', { name: /^Filter/ }).click()
    const filterBy = page.getByRole('combobox', { name: 'Filter by' })
    await filterBy.focus()
    await filterBy.selectOption(filter)
    await page.keyboard.press('Tab')
    await expect(page.getByLabel(filter, { exact: true })).toBeFocused()
    await page.keyboard.type(`${day.slice(5, 7)}${day.slice(8)}${day.slice(0, 4)}`) // as the browser shows it in the United States
  }
  await page.goto(`/people?nameContains=${encodeURIComponent(name)}`)
  await typeDay('Created from', from)
  await expectAccessible(page)
  await page.keyboard.press('Enter')
  await expect(page).toHaveURL(new RegExp(`createdOnMin=${from}$`))
  await expect(page.getByRole('link', { name })).toBeVisible()

  await typeDay('Created until', until)
  await page.keyboard.press('Tab') // the calendar
  await page.keyboard.press('Tab')
  await page.keyboard.type('0230P')
  await page.keyboard.press('Enter')
  await expect(page).toHaveURL(new RegExp(`createdOnMax=${until}T14%3A30$`))
  await expect(page.getByRole('link', { name })).toBeVisible()

  // a day that isn't complete is refused by the browser, and nothing is applied
  await page.getByRole('button', { name: /^Filter/ }).click()
  await page.getByRole('combobox', { name: 'Filter by' }).selectOption('Created until')
  await page.getByLabel('Created until', { exact: true }).focus()
  await page.keyboard.press('Backspace')
  await page.keyboard.press('Enter')
  await expect(page.getByRole('search')).toBeVisible()
  await expect(page).toHaveURL(new RegExp(`createdOnMax=${until}T14%3A30$`))

  await page.goto(`/people?nameContains=${encodeURIComponent(name)}&createdOnMax=${from}`)
  await expect(page.getByText('No people match your filters')).toBeVisible()
})

test('a time zone is found in the list of the api with the keyboard, and shown on the page of the person', async ({ page }) => {
  await signIn(page, administrator)
  await expect(page.getByRole('navigation', { name: 'Main' })).toBeVisible() // signed in
  await page.goto('/people/new')
  await page.getByLabel('Display name').fill('Someone in India')
  const timeZone = page.getByRole('combobox', { name: 'Time zone' })
  await timeZone.focus()
  await expect(timeZone).toHaveValue('Not set')

  // things that only a real browser does: the list scrolls but isn't a stop for Tab, and a click selects the text
  await page.keyboard.press('ArrowDown')
  await expect(page.getByRole('option', { name: 'Africa/Abidjan' })).toBeVisible()
  await page.keyboard.press('Tab')
  await expect(page.getByRole('button', { name: 'Save' })).toBeFocused()
  await timeZone.click()
  await page.getByRole('option', { name: 'Africa/Abidjan' }).click()
  await timeZone.click()

  await page.keyboard.type('india')
  await expect(page.getByRole('option', { name: 'Asia/Kolkata India' })).toBeVisible()
  await expectAccessible(page)
  await page.keyboard.press('Enter')
  await expect(timeZone).toHaveValue('Asia/Kolkata')
  await expect(page.getByRole('listbox')).toBeHidden()
  await page.getByRole('button', { name: 'Save' }).click()

  await expect(page.getByRole('heading', { name: 'Someone in India', level: 1 })).toBeVisible()
  await expect(page.getByRole('definition').filter({ hasText: 'Asia/Kolkata' })).toBeVisible()
})

test('a phone number starts with the country of the time zone, and is added with only the keyboard after searching for another one', async ({ page }) => {
  await signIn(page, administrator)
  await expect(page.getByRole('navigation', { name: 'Main' })).toBeVisible() // signed in
  await page.goto('/people/new')
  await page.getByLabel('Display name').fill('Someone with a phone')
  await page.getByRole('combobox', { name: 'Time zone' }).fill('london')
  await page.getByRole('option', { name: 'Europe/London United Kingdom' }).click()
  await page.getByRole('button', { name: 'Save' }).click()
  const timeZones = page.waitForResponse((response) => response.url().includes('/iana-time-zones'))
  await page.getByRole('link', { name: 'Edit contact details' }).click()
  await (await timeZones).finished() // without them a new number has no country

  await page.getByRole('button', { name: 'Add phone number' }).focus()
  await page.keyboard.press('Enter')
  const country = page.getByRole('combobox', { name: 'Country 1' })
  const phone = page.getByRole('textbox', { name: 'Phone number 1' })
  await expect(phone).toBeFocused()
  await expect(country).toHaveValue('United Kingdom (+44)')
  await page.keyboard.press('Shift+Tab')
  await expect(country).toBeFocused()
  await page.keyboard.type('nether')
  await expect(page.getByRole('option', { name: 'Netherlands (+31)', exact: true })).toBeVisible()
  await expectAccessible(page)
  await page.keyboard.press('Enter')
  await expect(country).toHaveValue('Netherlands (+31)')
  await page.keyboard.press('Tab')
  await expect(phone).toBeFocused()
  await page.keyboard.type('0612345678')
  await page.keyboard.type('x')
  await expect(phone).toHaveAccessibleDescription('Phone number 1 can only have digits, without an extension or other text')
  await page.keyboard.press('Backspace')
  await expect(phone).toHaveAttribute('aria-invalid', 'false')
  await page.keyboard.press('Enter') // saves

  await expect(page.getByRole('heading', { name: 'Someone with a phone', level: 1 })).toBeVisible()
  await expect(page.getByRole('cell', { name: '+31 6 12345678' })).toBeVisible()
})

// the tests share this administrator and run at the same time, so no other test may depend on this time zone or on a time
test('changing the own time zone changes the times on the pages without signing in again', async ({ page }) => {
  await signIn(page, administrator)
  const menu = page.getByRole('navigation', { name: 'Main' })
  await expect(menu).toBeVisible()
  const chooseTimeZone = async (text: string, option: string) => {
    await page.getByRole('link', { name: 'Profile' }).click()
    await page.getByRole('link', { name: 'Edit', exact: true }).click()
    await page.getByRole('combobox', { name: 'Time zone' }).fill(text)
    await page.getByRole('option', { name: option }).click()
    await page.getByRole('button', { name: 'Save' }).click()
    await expect(page.getByRole('heading', { name: 'Profile', level: 1 })).toBeVisible()
  }
  // when the first user was created, in the full format: the time, and the name of the time zone
  const getTime = async () => {
    await menu.getByRole('link', { name: 'Users' }).click()
    const time = page.getByRole('table').getByRole('time').first()
    await expect(time).toBeVisible()
    return (await time.getAttribute('title'))!
  }

  try {
    await chooseTimeZone('tokyo', 'Asia/Tokyo Japan')
    expect(await getTime()).toContain('Japan Standard Time')
    await chooseTimeZone('kolkata', 'Asia/Kolkata India')
    expect(await getTime()).toContain('India Standard Time')
  } finally {
    await page.goto('/profile/edit')
    await page.getByRole('combobox', { name: 'Time zone' }).click()
    await page.getByRole('option', { name: 'Same as my browser' }).click()
    await page.getByRole('button', { name: 'Save' }).click()
    await expect(page.getByRole('heading', { name: 'Profile', level: 1 })).toBeVisible()
  }
})

test('an administrator can change, disable, enable and delete a user', async ({ page }) => {
  await signIn(page, administrator)
  await expect(page.getByRole('navigation', { name: 'Main' })).toBeVisible() // signed in
  const username = `e2e-${randomUUID()}`
  const { id } = await createUser(page, username)
  await page.goto(`/users/${id}`)

  await page.getByRole('link', { name: 'Edit', exact: true }).click()
  await expect(page.getByRole('heading', { name: 'Edit user', level: 1 })).toBeFocused()
  await expect(page.getByLabel('Username')).toHaveValue(username)
  await expectAccessible(page)
  await page.getByLabel('Username').fill(`${username}-new`)
  await page.getByRole('button', { name: 'Save' }).click()
  await expect(page.getByRole('heading', { name: `${username}-new`, level: 1 })).toBeFocused()

  await page.getByRole('button', { name: 'Disable' }).click()
  await expect(page.getByText(/^Disable e2e-/)).toBeFocused()
  await expectAccessible(page)
  await page.getByRole('button', { name: 'Disable' }).click()
  await expect(page.getByRole('button', { name: 'Enable' })).toBeVisible()
  await expect(page.getByRole('heading', { level: 1 })).toBeFocused()
  await expectAccessible(page)

  // only a real browser takes the focus away from a button that is disabled
  await page.route(`**/api/v1/users/${id}/disabled`, (route) => route.fulfill({ contentType: 'application/problem+json', json: { detail: 'Refused by the test' }, status: 403 }))
  await page.getByRole('button', { name: 'Enable' }).click()
  await expect(page.getByRole('alert')).toContainText('Refused by the test')
  await expect(page.getByRole('button', { name: 'Enable' })).toBeFocused()
  await expectAccessible(page)
  await page.unroute(`**/api/v1/users/${id}/disabled`)
  await page.keyboard.press('Enter')
  await expect(page.getByRole('button', { name: 'Disable' })).toBeVisible()
  await expect(page.getByRole('heading', { level: 1 })).toBeFocused()
  await expect(page.getByRole('alert')).toHaveCount(0)

  await page.getByRole('button', { name: 'Delete user' }).click()
  await expect(page.getByText(/^Delete e2e-/)).toBeFocused()
  await expectAccessible(page)
  await page.getByRole('button', { name: 'Delete', exact: true }).click()
  await expect(page).toHaveURL(/\/users$/)
  await expect(page.getByRole('heading', { name: 'Users', level: 1 })).toBeFocused()
  await page.goto(`/users/${id}`)
  await expect(page.getByText(/^Deleted on/)).toBeVisible()
  await expect(page.getByRole('button', { name: 'Delete user' })).toHaveCount(0)
})

test('an administrator can give a user a role and a permission, find the user by the role, and take them away', async ({ page }) => {
  await signIn(page, administrator)
  await expect(page.getByRole('navigation', { name: 'Main' })).toBeVisible() // signed in
  const username = `e2e-${randomUUID()}`
  const { id } = await createUser(page, username)
  await page.goto(`/users/${id}`)
  await page.getByRole('link', { name: 'Access', exact: true }).click()
  await expect(page.getByRole('heading', { name: `Access of ${username}`, level: 1 })).toBeFocused()
  await expect(page.getByText('None', { exact: true })).toHaveCount(2)
  await expectAccessible(page)

  await page.getByRole('button', { name: 'Add permission' }).click()
  await page.getByRole('combobox', { name: 'Permission' }).fill('countries.read')
  await page.getByRole('option', { name: /^countries.read/ }).click()
  const row = page.getByRole('table', { name: 'Permissions' }).getByRole('row', { name: /^countries.read/ })
  await expect(row).toContainText('Will be added')
  await page.getByRole('button', { name: 'Add role' }).click()
  await expect(page.getByRole('combobox', { name: 'Role' })).toBeFocused()
  await page.keyboard.type('administrator')
  await expect(page.getByRole('option', { name: 'Administrator', exact: true })).toBeVisible()
  await expectAccessible(page)
  await page.keyboard.press('Enter')
  await expect(page.getByRole('status')).toHaveText('Not saved yet: 1 role to add, 1 direct permission to add')
  await expect(page.getByRole('row', { name: /^users.manage-access/ })).toContainText('Will be added')
  await expectAccessible(page)
  await page.getByRole('link', { name: 'Profile' }).click()
  await expect(page.getByText("You have changes that aren't saved. Leave this page?")).toBeFocused()
  await expectAccessible(page)
  await page.getByRole('button', { name: 'Stay' }).click()
  await page.getByRole('button', { name: 'Save' }).click()
  await expect(row.getByRole('cell', { name: '[Direct], Administrator', exact: true })).toBeVisible()
  await expect(page.getByRole('heading', { level: 1 })).toBeFocused()
  await expectAccessible(page)

  // the page of the role leads to exactly the users who have it, also with a name that an address can't have as it is
  const roleName = `e2e R&D + 100% ${randomUUID()}`
  const roleId = await page.evaluate(async (name) => (await fetch('/api/v1/roles', { body: JSON.stringify({ name }), headers: { 'Content-Type': 'application/json' }, method: 'POST' })).headers.get('Entity-Id'), roleName)
  await page.goto(`/roles/${roleId}`)
  await page.getByRole('link', { name: 'Users with this role' }).click()
  await expect(page.getByRole('heading', { name: 'Users', level: 1 })).toBeFocused()
  await expect(page.getByText('No users match your filters')).toBeVisible()
  await page.goto(`/users/${id}/access`)
  await page.getByRole('button', { name: 'Add role' }).click()
  await page.getByRole('combobox', { name: 'Role' }).fill(roleName)
  await page.getByRole('option', { name: roleName }).click()
  await page.getByRole('button', { name: 'Save' }).click()
  await expect(page.getByRole('button', { name: `Remove role ${roleName}` })).toBeVisible()
  await page.getByRole('table', { name: 'Roles' }).getByRole('link', { name: roleName }).click()
  await page.getByRole('link', { name: 'Users with this role' }).click()
  await expect(page.getByRole('button', { name: `Remove filter Role: ${roleName}` })).toBeVisible()
  await expect(page.getByRole('table').getByRole('link')).toHaveText([username])
  await expectAccessible(page)
  await page.getByRole('link', { name: username }).click()
  await page.getByRole('link', { name: 'Access', exact: true }).click()
  await page.getByRole('button', { name: `Remove role ${roleName}` }).click()
  await page.getByRole('button', { name: 'Remove role Administrator' }).click()
  await expect(page.getByRole('button', { name: 'Undo role Administrator' })).toBeFocused()

  // someone else gives and takes away the same in the meantime, which the page only notices when saving
  const statuses = await page.evaluate(async (id) => {
    const send = async (method: string) => (await fetch(`/api/v1/users/${id}/permissions/labels.read`, { method })).status
    return [await send('PUT'), await send('DELETE')]
  }, id)
  expect(statuses).toEqual([204, 204])
  await page.getByRole('button', { name: 'Save' }).click()
  await expect(page.getByRole('alert')).toHaveText('Something was changed and changed back since you opened this page. Check your changes and save again.')
  await expect(page.getByRole('alert')).toBeFocused()
  await expectAccessible(page)
  await page.getByRole('button', { name: 'Remove direct permission countries.read' }).click()
  await expect(page.getByRole('status')).toHaveText('Not saved yet: 2 roles to remove, 1 direct permission to remove')
  await page.getByRole('button', { name: 'Save' }).click()
  await expect(page.getByText('None', { exact: true })).toHaveCount(2)
  await expect(page.getByRole('heading', { level: 1 })).toBeFocused()
})

test('users are filtered by a role with only the keyboard, and the link still works after the role is renamed', async ({ page }) => {
  await signIn(page, administrator)
  await expect(page.getByRole('navigation', { name: 'Main' })).toBeVisible() // signed in
  const username = `e2e-${randomUUID()}`
  const { id } = await createUser(page, username)
  const name = randomUUID()
  const send = (method: string, path: string, body?: object, ifMatch?: string) =>
    page.evaluate(
      async ({ body, ifMatch, method, path }) => {
        const response = await fetch(`/api/v1${path}`, { body: body && JSON.stringify(body), headers: { 'Content-Type': 'application/json', ...(ifMatch && { 'If-Match': ifMatch }) }, method })
        return { etag: response.headers.get('ETag')!, id: response.headers.get('Entity-Id')!, ok: response.ok }
      },
      { body, ifMatch, method, path },
    )
  const [, role] = [await send('POST', '/roles', { name: `${name} managers` }), await send('POST', '/roles', { name })]
  expect((await send('PUT', `/users/${id}/roles/${role.id}`)).ok).toBe(true)

  await page.goto('/users')
  await page.getByRole('button', { name: 'Filter' }).focus()
  await page.keyboard.press('Enter')
  const field = page.getByRole('combobox', { name: 'Role' })
  await expect(field).toBeFocused()
  await page.keyboard.type(name)
  await expect(page.getByRole('option', { name })).toHaveText([name, `${name} managers`])
  await expectAccessible(page)
  await page.keyboard.press('Enter')
  await expect(field).toHaveValue(name)
  await page.keyboard.press('Enter')
  await expect(page).toHaveURL(new RegExp(`/users\\?roleId=${role.id}$`))
  await expect(page.getByRole('button', { name: `Remove filter Role: ${name}` })).toBeVisible()
  await expect(page.getByRole('table').getByRole('link')).toHaveText([username])
  await expectAccessible(page)
  const link = page.url()

  // another role gets the name
  const { etag } = await send('GET', `/roles/${role.id}`)
  expect((await send('PUT', `/roles/${role.id}`, { name: `${name} renamed` }, etag)).ok).toBe(true)
  expect((await send('POST', '/roles', { name })).ok).toBe(true)
  await page.goto('/countries')
  await page.goto(link)
  await expect(page.getByRole('button', { name: `Remove filter Role: ${name} renamed` })).toBeVisible()
  await expect(page.getByRole('table').getByRole('link')).toHaveText([username])

  // Escape first closes the suggestions, and then the panel
  await page.getByRole('button', { name: 'Filter, 1 active' }).click()
  await expect(field).toHaveValue(`${name} renamed`)
  await page.keyboard.type(name)
  await expect(page.getByRole('listbox', { name: 'Role choices' })).toBeVisible()
  await page.keyboard.press('Escape')
  await expect(page.getByRole('listbox', { name: 'Role choices' })).toBeHidden()
  await expect(field).toHaveValue(`${name} renamed`)
  await page.keyboard.type(name)
  await page.getByRole('button', { name: 'Apply' }).click()
  await expect(field).toHaveAccessibleDescription('Choose a role')
  await expect(field).toBeFocused()
  await expectAccessible(page)
  await page.keyboard.press('Escape')
  await expect(page.getByRole('search')).toBeHidden()
  await expect(page).toHaveURL(link)
})

test('typing the name of a role and pressing Enter at once never gives another role', async ({ page }) => {
  await signIn(page, administrator)
  await expect(page.getByRole('navigation', { name: 'Main' })).toBeVisible() // signed in
  const { id } = await createUser(page, `e2e-${randomUUID()}`)
  const text = randomUUID()
  const names = [`Assistant ${text}`, text, `${text} managers`] // the one that was meant isn't the first one by name
  for (const name of names) {
    const status = await page.evaluate(async (name) => (await fetch('/api/v1/roles', { body: JSON.stringify({ name }), headers: { 'Content-Type': 'application/json' }, method: 'POST' })).status, name)
    expect(status).toBe(201)
  }

  await page.goto(`/users/${id}/access`)
  await page.getByRole('button', { name: 'Add role' }).click()
  const field = page.getByRole('combobox', { name: 'Role' })
  await field.click()
  await expect(page.getByRole('option').nth(1)).toBeVisible() // the first roles by name, which Enter would choose from
  await page.keyboard.type(text)
  await page.keyboard.press('Enter')
  await expect(page.getByRole('option')).toHaveText([text, `${text} managers`, `Assistant ${text}`])
  await page.keyboard.press('Enter')
  const rows = page.getByRole('table', { name: 'Roles' }).getByRole('row')
  await expect(rows).toHaveText([/^Role/, `${text}UndoWill be added`])

  // the same again doesn't give the next one
  await expect(field).toBeFocused()
  await page.keyboard.type(text)
  await expect(page.getByRole('option').first()).toHaveText(`${text}Already given`)
  await expectAccessible(page)
  await page.keyboard.press('Enter')
  await expect(rows).toHaveCount(2)

  // the first entry is above "Close", which doesn't get the second click of a double click
  await field.fill(`${text} managers`)
  await page.getByRole('option', { name: `${text} managers` }).dblclick({ position: { x: 25, y: 14 } })
  await expect(rows).toHaveText([/^Role/, `${text}UndoWill be added`, `${text} managersUndoWill be added`])
  await expect(field).toBeFocused()

  // the rest with only the keyboard: undo the second one, and save the first one
  await page.keyboard.press('Tab') // from the field to "Close"
  await expect(page.getByRole('button', { name: 'Close' })).toBeFocused()
  for (const name of [text, `Undo role ${text}`, `${text} managers`, `Undo role ${text} managers`]) {
    await page.keyboard.press('Tab')
    await expect(rows.getByRole('link', { name, exact: true }).or(page.getByRole('button', { name, exact: true }))).toBeFocused()
  }
  await page.keyboard.press('Enter')
  await expect(page.getByRole('heading', { name: 'Roles', exact: true })).toBeFocused()
  await expect(rows).toHaveCount(2)
  for (let i = 0; i < 30 && !(await page.evaluate(() => document.activeElement?.textContent === 'Save')); i++) await page.keyboard.press('Tab')
  await page.keyboard.press('Enter')
  await expect(rows).toHaveText([/^Role/, text])
  await expect(page.getByRole('heading', { level: 1 })).toBeFocused()
  await page.reload()
  await expect(rows).toHaveText([/^Role/, text])
})

test('someone who may only see access finds it from the list of users, and has nothing to change it', async ({ browser, page, request }) => {
  const { id, username } = await register(page, request)
  const administratorPage = await browser.newPage()
  await signIn(administratorPage, administrator)
  await expect(administratorPage.getByRole('navigation', { name: 'Main' })).toBeVisible() // signed in
  const statuses = await administratorPage.evaluate(async (id) => {
    const statuses = []
    for (const permission of ['users.read', 'users.read-access']) statuses.push((await fetch(`/api/v1/users/${id}/permissions/${permission}`, { method: 'PUT' })).status)
    return statuses
  }, id)
  expect(statuses).toEqual([204, 204])
  await administratorPage.close()

  await page.goto(`/users?usernameContains=${username}`)
  await page.getByRole('link', { name: username }).click()
  await page.getByRole('link', { name: 'Access', exact: true }).click()
  await expect(page.getByRole('heading', { name: `Access of ${username}`, level: 1 })).toBeFocused()
  await expect(page.getByRole('table', { name: 'Permissions' }).getByRole('row', { name: 'users.read-access [Direct]' })).toBeVisible()
  await expect(page.getByRole('main').getByRole('button')).toHaveCount(0)
  await expectAccessible(page)
  expect(await page.evaluate(async (id) => (await fetch(`/api/v1/users/${id}/permissions/users.read`, { method: 'DELETE' })).status, id)).toBe(403)
})

test('an administrator can add a role, change its permissions, rename it and delete it, but not the Administrator role', async ({ page }) => {
  await signIn(page, administrator)
  const menu = page.getByRole('navigation', { name: 'Main' })
  await menu.getByRole('link', { name: 'Roles' }).click()
  await expect(page.getByRole('heading', { name: 'Roles', level: 1 })).toBeFocused()
  await expectAccessible(page)

  await page.getByRole('link', { name: 'Administrator', exact: true }).click()
  await expect(page.getByText("This role has every permission, and can't be changed or deleted.")).toBeVisible()
  await expect(page.getByRole('button', { name: 'Delete role' })).toHaveCount(0)
  await expectAccessible(page)
  await page.goBack()

  const firstName = `e2e ${randomUUID()}`
  const name = `${firstName} renamed`
  await page.getByRole('link', { name: 'Add', exact: true }).click()
  await expect(page.getByRole('heading', { name: 'Add role', level: 1 })).toBeFocused()
  await expectAccessible(page)
  await page.getByLabel('Name').fill('administrator') // capitals don't matter for whether it is taken
  await page.getByRole('button', { name: 'Save' }).click()
  await expect(page.getByRole('alert')).toContainText('already exists')
  await expect(page.getByLabel('Name')).toBeFocused()
  await expectAccessible(page)

  // with a permission from the start, chosen by what it allows
  await page.getByLabel('Name').fill(firstName)
  await page.getByRole('button', { name: 'Add permission' }).click()
  await expect(page.getByRole('combobox', { name: 'Permission' })).toBeFocused()
  await page.keyboard.type('list of countries')
  await expect(page.getByRole('option', { name: /^countries.read/ })).toBeVisible()
  await expectAccessible(page)
  await page.keyboard.press('Enter')
  await expect(page.getByRole('row', { name: /^countries.read/ })).toContainText('Will be added')
  await expect(page.getByRole('combobox', { name: 'Permission' })).toBeFocused()
  await menu.getByRole('link', { name: 'Users' }).click()
  await expect(page.getByText("You have changes that aren't saved. Leave this page?")).toBeFocused()
  await expectAccessible(page)
  await page.getByRole('button', { name: 'Stay' }).click()
  await page.getByRole('button', { name: 'Save' }).click()
  await expect(page.getByRole('heading', { name: firstName, level: 1 })).toBeFocused()
  await expect(page.getByText('No user has this role')).toBeVisible()
  const address = page.url()

  // the rest with only the keyboard: remove the permission, add another one, and save both
  const rows = page.getByRole('table', { name: 'Permissions' }).getByRole('row')
  await page.getByRole('button', { name: 'Add permission' }).focus()
  await page.keyboard.press('Tab')
  await expect(page.getByRole('button', { name: 'Remove permission countries.read' })).toBeFocused()
  await page.keyboard.press('Enter')
  await expect(page.getByRole('button', { name: 'Undo permission countries.read' })).toBeFocused()
  await page.keyboard.press('Shift+Tab')
  await page.keyboard.press('Enter')
  await expect(page.getByRole('combobox', { name: 'Permission' })).toBeFocused()
  await page.keyboard.type('labels.read')
  await expect(page.getByRole('option')).toHaveText([/^labels\.read/]) // not only one option, because 'Loading...' is one too
  await page.keyboard.press('Enter')
  await expect(rows).toHaveText([/^Permission/, 'labels.readUndoWill be added', 'countries.readUndoWill be removed'])
  await expectAccessible(page)
  for (const name of ['Close', 'Undo permission labels.read', 'Undo permission countries.read', 'Save']) {
    await page.keyboard.press('Tab')
    await expect(page.getByRole('button', { name })).toBeFocused()
  }
  await page.keyboard.press('Enter')
  await expect(rows).toHaveText([/^Permission/, 'labels.read'])
  await expect(page.getByRole('heading', { name: firstName, level: 1 })).toBeFocused()
  await expectAccessible(page)

  // the changes of the permissions don't get in the way of a new name
  await page.getByRole('link', { name: 'Edit', exact: true }).click()
  await expect(page.getByRole('heading', { name: 'Edit role', level: 1 })).toBeFocused()
  await expect(page.getByLabel('Name')).toHaveValue(firstName)
  await expectAccessible(page)
  await page.getByLabel('Name').fill(name)
  await page.getByRole('button', { name: 'Save' }).click()
  await expect(page.getByRole('heading', { name, level: 1 })).toBeFocused()

  await page.getByRole('button', { name: 'Delete role' }).click()
  await expect(page.getByText(`Delete the role ${name}?`)).toBeFocused()
  await expectAccessible(page)
  await page.getByRole('button', { name: 'Cancel' }).click()
  await expect(page.getByRole('button', { name: 'Delete role' })).toBeFocused()
  await page.keyboard.press('Enter')
  await page.getByRole('button', { name: 'Delete', exact: true }).click()
  await expect(page).toHaveURL(/\/roles$/)
  await page.goto(address)
  await expect(page.getByText(/^Deleted on/)).toBeVisible()
  await expect(page.getByRole('button', { name: 'Delete role' })).toHaveCount(0)
  await expectAccessible(page)
})

// a page with a form, which returns to the page with the link
async function openAndCancel(page: Page, link: string, heading: string) {
  const address = page.url()
  await page.getByRole('link', { name: link, exact: true }).click()
  await expect(page.getByRole('heading', { name: heading, level: 1 })).toBeFocused()
  await expect(page.getByRole('form', { name: heading })).toBeVisible()
  await expectAccessible(page)
  await page.getByRole('button', { name: 'Cancel' }).click()
  await expect(page).toHaveURL(address)
}
