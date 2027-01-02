import { randomUUID } from 'node:crypto'
import type { Locator, Page } from '@playwright/test'
import { administrator, signIn } from './keycloak.ts'
import { createUser, expect, expectAccessible, test } from './test.ts'

// how many pixels of a list are out of sight, for which it scrolls sideways
const getListOverflow = (page: Page) => page.evaluate(() => Math.max(0, ...[...document.querySelectorAll('.scrolls')].map((x) => x.scrollWidth - x.clientWidth)))

// a page that is still loading, or shows an error, is never too wide: wait for its content first
async function expectFits(page: Page, content: Locator) {
  await expect(page.getByRole('heading', { level: 1 })).toBeVisible()
  await expect(content).toBeVisible()
  await expect(page.getByText('Loading...')).toBeHidden()
  await expect(page.getByRole('alert')).toBeHidden()
  await expectNotTooWide(page)
}

async function expectNotTooWide(page: Page) {
  const { clientWidth, scrollWidth } = await page.evaluate(() => ({ clientWidth: document.documentElement.clientWidth, scrollWidth: document.documentElement.scrollWidth }))
  expect(scrollWidth, page.url()).toBeLessThanOrEqual(clientWidth)
  expect(await getListOverflow(page), page.url()).toBeLessThanOrEqual(0) // a list that is too wide scrolls inside the page
  await expectAccessible(page)
}

// the bar with what isn't saved yet stays at the bottom of the window, over the rest of the page
async function expectNotBehindBar(page: Page, button: Locator) {
  await expect(button).toBeFocused()
  await expect(async () => {
    const [row, bar] = [await button.boundingBox(), await page.locator('.changes').boundingBox()]
    expect(row!.y).toBeGreaterThanOrEqual(0)
    expect(row!.y + row!.height).toBeLessThanOrEqual(bar!.y)
  }).toPass()
}

// a new role with a permission of its own, given to the user, who then has one of the role and one of their own
async function giveAccess(page: Page, id: string, roleName: string) {
  const statuses = await page.evaluate(
    async ([id, name]) => {
      const role = await fetch('/api/v1/roles', { body: JSON.stringify({ name }), headers: { 'Content-Type': 'application/json' }, method: 'POST' })
      const roleId = role.headers.get('Entity-Id')
      const paths = [`roles/${roleId}/permissions/people.read-contact-details`, `users/${id}/roles/${roleId}`, `users/${id}/permissions/countries.read`]
      const statuses = [role.status]
      for (const path of paths) statuses.push((await fetch(`/api/v1/${path}`, { method: 'PUT' })).status)
      return statuses
    },
    [id, roleName],
  )
  expect(statuses).toEqual([201, 204, 204, 204])
}

test('no page is wider than a phone, also with long names, and the lists and contact details show cards', async ({ page }) => {
  test.slow() // it checks every page, which takes much longer than the other tests
  await page.setViewportSize({ width: 360, height: 720 })
  await signIn(page, administrator)
  await expect(page.getByRole('navigation', { name: 'Main' })).toBeVisible() // signed in
  const unique = randomUUID().replaceAll('-', '')
  const longName = (prefix: string, length: number) => `${prefix}${unique}`.padEnd(length, 'x')
  const displayName = longName('D', 200) // the lengths are Person.MaxLengthDisplayName, MaxLengthGivenName and MaxLengthFamilyName in src/Domain
  const givenName = longName('G', 100)

  await page.goto('/people/new')
  await page.getByLabel('Display name').fill(displayName)
  await page.getByLabel('Given name').fill(givenName)
  await page.getByLabel('Family name').fill(longName('F', 100))
  await page.getByRole('button', { name: 'Save' }).click()
  await expect(page.getByRole('heading', { name: displayName, level: 1 })).toBeVisible()
  const personAddress = new URL(page.url()).pathname
  const emailAddress = `${longName('e', 242)}@example.com` // EmailAddress.MaxLengthAddress
  await page.getByRole('link', { name: 'Edit contact details' }).click()
  await page.getByRole('button', { name: 'Add email address' }).click()
  await page.getByLabel('Email address 1', { exact: true }).fill(emailAddress)
  await page.getByRole('button', { name: 'Add phone number' }).click()
  await page.getByLabel('Phone number 1', { exact: true }).fill('+2463800000') // of the country with the longest name
  await page.getByRole('button', { name: 'Save' }).click()
  await expect(page.getByRole('cell', { name: emailAddress })).toBeVisible()
  await expect(page.getByRole('cell', { name: '+246 380 0000' })).toBeVisible()

  await page.goto('/')
  await expectFits(page, page.getByRole('navigation', { name: 'Main' }))

  await page.goto('/countries')
  await expectFits(page, page.getByRole('table'))
  await expect(page.getByRole('columnheader', { name: 'Name' })).toBeVisible()
  await expect(page.getByRole('combobox', { name: 'Sort by' })).toHaveCount(0)
  await page.goto('/countries?nameContains=Turkmenistan') // the widest word of all names
  await expectFits(page, page.getByRole('cell', { name: 'Turkmenistan' }))

  await page.goto('/users')
  await expectFits(page, page.getByRole('table'))
  await expect(page.getByRole('combobox', { name: 'Sort by' })).toBeVisible()
  await expect(page.getByRole('columnheader', { name: 'Username' })).toBeHidden()

  const username = longName('u', 100) // User.MaxLengthUsername
  const { id: userId } = await createUser(page, username)
  await page.goto(`/users/${userId}`)
  await expectFits(page, page.getByRole('heading', { name: username, level: 1 }))
  await page.goto(`/users?deleted=Include&usernameContains=${username}`)
  await expect(page.getByRole('cell', { name: 'Deleted No' })).toBeVisible() // a card shows the label, which alone would say the opposite
  await expectFits(page, page.getByRole('link', { name: username }))

  // filtering makes sure that the list contains the long name, and shows the longest badge that finds something
  await page.goto('/people')
  await page.getByRole('button', { name: 'Filter' }).click()
  await expectFits(page, page.getByRole('search', { name: 'Filter people' }))
  await page.getByRole('searchbox', { name: 'Name contains' }).fill(displayName)
  await page.getByRole('button', { name: 'Apply' }).click()
  await expect(page.getByRole('link', { name: displayName })).toBeVisible()
  await expect(page.getByRole('button', { name: `Remove filter Name contains: ${displayName}` })).toBeVisible()
  await expectFits(page, page.getByRole('table'))
  await page.getByRole('button', { name: 'Filter, 1 active' }).click()
  await page.getByRole('combobox', { name: 'Filter by' }).selectOption('Created until')
  await expectFits(page, page.getByLabel('Time (optional)'))
  await page.getByRole('button', { name: 'Filter, 1 active' }).click() // closes it
  const sortBy = page.getByRole('combobox', { name: 'Sort by' })
  await expect(sortBy).toBeVisible()
  await expect(page.getByRole('columnheader', { name: 'Given name' })).toBeHidden()
  await expect(page.getByRole('cell', { name: `Given name ${givenName}`, exact: true })).toBeVisible() // the cards show the labels
  await sortBy.selectOption('Given name')
  await expect(page).toHaveURL(/sort=GivenName/)
  await expect(sortBy).toHaveValue('GivenName')
  await expect(page.getByRole('table', { name: 'Sorted by Given name (ascending)' })).toBeVisible()
  await expect(page.getByRole('link', { name: displayName })).toBeVisible()
  await page.getByRole('button', { name: 'Ascending, change to descending' }).click()
  await expect(page.getByRole('button', { name: 'Descending, change to ascending' })).toBeVisible()
  await expectFits(page, page.getByRole('table'))

  await page.goto('/people/new')
  await expectFits(page, page.getByRole('form', { name: 'Add person' }))
  await page.getByRole('combobox', { name: 'Time zone' }).click()
  await expect(page.getByRole('option', { name: 'Africa/Abidjan' })).toBeVisible()
  await expectFits(page, page.getByRole('listbox', { name: 'Time zone choices' }))
  await page.goto(personAddress)
  const emailAddresses = page.getByRole('table', { name: 'Email addresses' })
  await expectFits(page, emailAddresses)
  await expect(emailAddresses.getByRole('columnheader', { name: 'Source' })).toBeHidden()
  await expect(emailAddresses.getByRole('cell', { name: 'Source Entered here' })).toBeVisible() // the cards show the labels
  await page.goto(`${personAddress}/edit`)
  await expectFits(page, page.getByRole('form', { name: 'Edit person' }))
  await page.goto(`${personAddress}/contact-details/edit`)
  await expectFits(page, page.getByRole('form', { name: 'Edit contact details' }))
  const country = page.getByRole('combobox', { name: 'Country 1' })
  await expect(country).toHaveValue('British Indian Ocean Territory (+246)')
  await country.click()
  await expect(page.getByRole('option', { name: 'British Indian Ocean Territory (+246)' })).toBeVisible()
  await expectFits(page, page.getByRole('listbox', { name: 'Country 1 choices' }))

  await page.goto('/profile')
  await expectFits(page, page.getByRole('link', { name: 'Edit contact details' }))
  await page.goto('/profile/edit')
  await expectFits(page, page.getByRole('form', { name: 'Edit your details' }))
  await page.goto('/profile/contact-details/edit')
  await expectFits(page, page.getByRole('form', { name: 'Edit your contact details' }))
  await page.goto('/profile/preferences')
  await expectFits(page, page.getByLabel('Main color'))
  await page.getByRole('button', { name: 'Reset all preferences' }).click()
  await expectFits(page, page.getByText(/^Reset all preferences\?/))

  await page.goto('/system')
  await expectFits(page, page.getByRole('form', { name: 'Change the mode' }))
})

test('no page about a user is wider than a phone, also with a long username', async ({ page }) => {
  await page.setViewportSize({ width: 360, height: 720 })
  await signIn(page, administrator)
  await expect(page.getByRole('navigation', { name: 'Main' })).toBeVisible() // signed in
  const username = `u${randomUUID().replaceAll('-', '')}`.padEnd(100, 'x') // User.MaxLengthUsername
  const { id } = await createUser(page, username)

  const roleName = `r${randomUUID().replaceAll('-', '')}`.padEnd(100, 'x') // Role.MaxLengthName
  await giveAccess(page, id, roleName)
  await page.goto(`/users/${id}/access`)
  await expectFits(page, page.getByRole('table', { name: 'Permissions' }))
  // a card shows a trash can without the label of its column, and nothing for a permission that can't be removed here
  const cells = (permission: string) => page.getByRole('row', { name: new RegExp(`^${permission}`) }).locator('td')
  await expect(cells('countries.read').last().getByRole('button')).toBeVisible()
  await expect(cells('people.read-contact-details').last()).toBeHidden()
  const label = (cell: Locator) => cell.evaluate((element) => getComputedStyle(element, '::before').content)
  expect(await label(cells('countries.read').nth(1))).toContain('From')
  expect(await label(cells('countries.read').last())).toBe('none')
  await page.getByRole('button', { name: `Remove role ${roleName}` }).click()
  await expectFits(page, page.getByText('Not saved yet: 1 role to remove'))
  await expectNotBehindBar(page, page.getByRole('button', { name: `Undo role ${roleName}` }))
  await page.getByRole('link', { name: 'Profile' }).click()
  await expectFits(page, page.getByText("You have changes that aren't saved. Leave this page?"))
  await page.getByRole('button', { name: 'Stay' }).click()
  await page.evaluate(async (id) => fetch(`/api/v1/users/${id}/roles/${(await (await fetch(`/api/v1/users/${id}/access`)).json() as { roles: { id: string }[] }).roles[0].id}`, { method: 'DELETE' }), id)
  await page.getByRole('button', { name: 'Save' }).click()
  await expect(page.getByRole('alert')).toHaveText(`This was already done. Changed in the meantime: “${roleName}” was removed.`)
  await expectNotTooWide(page)
  await page.reload()
  await page.getByRole('button', { name: 'Add role' }).click()
  await page.getByRole('combobox', { name: 'Role' }).click()
  await expectFits(page, page.getByRole('listbox', { name: 'Role choices' }))

  await page.goto(`/users?usernameContains=${username}`)
  await expectFits(page, page.getByRole('link', { name: username }))
  await page.goto(`/users/${id}`)
  await expectFits(page, page.getByRole('button', { name: 'Delete user' }))
  await page.getByRole('button', { name: 'Delete user' }).click()
  await expectFits(page, page.getByText(/^Delete u/))
  await page.getByRole('link', { name: 'Edit', exact: true }).click()
  await expectFits(page, page.getByRole('form', { name: 'Edit user' }))
})

test('the filter by a role is not wider than a phone, also with a long name', async ({ page }) => {
  await page.setViewportSize({ width: 360, height: 720 })
  await signIn(page, administrator)
  await expect(page.getByRole('navigation', { name: 'Main' })).toBeVisible() // signed in
  const username = `u${randomUUID().replaceAll('-', '')}`.padEnd(100, 'x') // User.MaxLengthUsername
  const { id } = await createUser(page, username)
  const roleName = `r${randomUUID().replaceAll('-', '')}`.padEnd(100, 'x') // Role.MaxLengthName
  await giveAccess(page, id, roleName)

  await page.goto('/users')
  await page.getByRole('button', { name: 'Filter' }).click()
  await page.keyboard.type(roleName.slice(0, 40))
  await expect(page.getByRole('option', { name: roleName })).toBeVisible()
  await expectFits(page, page.getByRole('listbox', { name: 'Role choices' }))
  await page.keyboard.press('Enter')
  await expectFits(page, page.getByRole('button', { name: 'Apply' }))
  await page.keyboard.press('Enter')
  await expectFits(page, page.getByRole('button', { name: `Remove filter Role: ${roleName}` }))
  await expectFits(page, page.getByRole('link', { name: username }))
})

test('the access of a user is not wider than a phone for someone who can not change it, also with long names', async ({ page }) => {
  await page.setViewportSize({ width: 360, height: 720 })
  await signIn(page, administrator)
  await expect(page.getByRole('navigation', { name: 'Main' })).toBeVisible() // signed in
  const { id } = await createUser(page, `u${randomUUID().replaceAll('-', '')}`.padEnd(100, 'x')) // User.MaxLengthUsername
  const roleName = `r${randomUUID().replaceAll('-', '')}`.padEnd(100, 'x') // Role.MaxLengthName
  await giveAccess(page, id, roleName)
  await page.route('**/api/v1/me', async (route) => {
    const response = await route.fetch()
    const user = (await response.json()) as { permissions: string[] }
    await route.fulfill({ json: { ...user, permissions: user.permissions.filter((x) => x !== 'users.manage-access') }, response })
  })

  await page.goto(`/users/${id}/access`)
  await expectFits(page, page.getByRole('table', { name: 'Permissions' }))
  await expect(page.getByRole('link', { name: roleName })).toBeVisible()
  await expect(page.getByRole('main').getByRole('button')).toHaveCount(0)
})

test('the profile and the own access are not wider than a phone, also with long names', async ({ page }) => {
  await page.setViewportSize({ width: 360, height: 720 })
  await signIn(page, administrator)
  await expect(page.getByRole('navigation', { name: 'Main' })).toBeVisible() // signed in
  const username = `u${randomUUID().replaceAll('-', '')}`.padEnd(100, 'x') // User.MaxLengthUsername
  const { id } = await createUser(page, username)
  const roleName = `r${randomUUID().replaceAll('-', '')}`.padEnd(100, 'x') // Role.MaxLengthName
  await giveAccess(page, id, roleName)
  const access = await page.evaluate(async (id) => (await (await fetch(`/api/v1/users/${id}/access`)).json()) as object, id)
  await page.route('**/api/v1/me/access', (route) => route.fulfill({ json: access }))
  await page.route('**/api/v1/me', async (route) => {
    const response = await route.fetch()
    await route.fulfill({ json: { ...((await response.json()) as object), username }, response })
  })

  await page.goto('/profile')
  await expectFits(page, page.getByText(username))
  await expectFits(page, page.getByRole('link', { name: 'Edit contact details' }))
  await page.getByRole('link', { name: 'Access', exact: true }).click()
  await expectFits(page, page.getByRole('table', { name: 'Permissions' }))
  await expect(page.getByRole('link', { name: roleName })).toBeVisible()
})

test('no page about roles is wider than a phone, also with a long name', async ({ page }) => {
  await page.setViewportSize({ width: 360, height: 720 })
  await signIn(page, administrator)
  await expect(page.getByRole('navigation', { name: 'Main' })).toBeVisible() // signed in
  const name = `r${randomUUID().replaceAll('-', '')}`.padEnd(100, 'x') // Role.MaxLengthName

  await page.goto('/roles/new')
  await expectFits(page, page.getByRole('form', { name: 'Add role' }))
  await page.getByLabel('Name').fill(name)
  await page.getByRole('button', { name: 'Add permission' }).click()
  await page.getByRole('combobox', { name: 'Permission' }).fill('people.read-contact-details')
  await page.getByRole('option', { name: /^people.read-contact-details/ }).click()
  await expectFits(page, page.getByRole('button', { name: 'Undo permission people.read-contact-details' }))
  await page.getByRole('link', { name: 'Profile' }).click()
  await expectFits(page, page.getByText("You have changes that aren't saved. Leave this page?"))
  await page.getByRole('button', { name: 'Stay' }).click()
  await page.getByRole('button', { name: 'Save' }).click()
  await expectFits(page, page.getByRole('heading', { name, level: 1 }))
  await page.getByRole('button', { name: 'Delete role' }).click()
  await expectFits(page, page.getByText(`Delete the role ${name}?`))
  await page.getByRole('button', { name: 'Add permission' }).click()
  await page.getByRole('combobox', { name: 'Permission' }).click()
  await expectFits(page, page.getByRole('listbox', { name: 'Permission choices' }))
  await page.getByRole('option', { name: /^entity-types.read/ }).click()
  await page.getByRole('button', { name: 'Remove permission people.read-contact-details' }).click()
  await expectFits(page, page.getByText('Not saved yet: 1 permission to add, 1 permission to remove'))
  await page.getByRole('button', { name: 'Undo all' }).click()
  // the bar appears where the row is
  const remove = page.getByRole('button', { name: 'Remove permission people.read-contact-details' })
  await remove.evaluate((element) => element.scrollIntoView({ block: 'end' }))
  await remove.click()
  await expectNotBehindBar(page, page.getByRole('button', { name: 'Undo permission people.read-contact-details' }))
  await page.getByRole('link', { name: 'Edit', exact: true }).click()
  await page.getByRole('button', { name: 'Leave' }).click()
  await expectFits(page, page.getByRole('form', { name: 'Edit role' }))

  await page.goto(`/roles?nameContains=${name}`)
  await expectFits(page, page.getByRole('link', { name }))
  await page.goto('/roles?nameContains=administrator')
  await page.getByRole('link', { name: 'Administrator', exact: true }).click()
  await expectFits(page, page.getByRole('table', { name: 'Permissions' }))
})

// nothing can add these items on the site, so the test replaces the answer of the api by one with the longest possible values
test('no page of what is only to look at is wider than a phone, also with long names', async ({ page }) => {
  await page.setViewportSize({ width: 360, height: 720 })
  await signIn(page, administrator)
  await expect(page.getByRole('navigation', { name: 'Main' })).toBeVisible() // signed in
  const id = randomUUID()

  const entityType = { id, key: 'wwww', name: 'W'.repeat(50) } // EntityType.LengthKey and MaxLengthName
  await page.route(`**/api/v1/entity-types/${id}`, (route) => route.fulfill({ json: entityType }))
  await page.route('**/api/v1/entity-types?*', (route) => route.fulfill({ json: { items: [entityType], startIndex: 0, totalCount: 1 } }))
  await page.goto('/entity-types')
  await expectFits(page, page.getByRole('link', { name: entityType.name }))
  await page.getByRole('link', { name: entityType.name }).click()
  await expectFits(page, page.getByRole('heading', { name: entityType.name, level: 1 }))
  await expect(page.getByRole('button', { name: 'Copy id' })).toBeVisible()

  const by = { by: { id: randomUUID(), name: 'W'.repeat(250), type: { key: 'labl', name: 'Label' } }, on: '2026-12-30T22:58:58Z' } // Label.MaxLengthName
  const label = { created: by, id, modified: by, name: 'W'.repeat(250) }
  await page.route(`**/api/v1/labels/${id}`, (route) => route.fulfill({ json: label }))
  await page.route('**/api/v1/labels?*', (route) => route.fulfill({ json: { items: [label], startIndex: 0, totalCount: 1 } }))
  await page.goto('/labels')
  await expectFits(page, page.getByRole('link', { name: label.name }))
  await page.getByRole('link', { name: label.name }).click()
  await expectFits(page, page.getByRole('heading', { name: label.name, level: 1 }))
  await expect(page.getByRole('button', { name: 'Copy id' })).toBeVisible()

  const ended = '2026-12-31T23:59:59Z'
  const process = { ...label, endedOn: ended, failedOn: ended, message: 'M'.repeat(250), startedOn: by.on, status: 'Failed' } // Process.MaxLengthMessage
  await page.route(`**/api/v1/processes/${id}`, (route) => route.fulfill({ json: process }))
  await page.route('**/api/v1/processes?*', (route) => route.fulfill({ json: { items: [process], startIndex: 0, totalCount: 1 } }))
  await page.goto('/processes')
  await expectFits(page, page.getByRole('link', { name: process.name }))
  await page.getByRole('link', { name: process.name }).click()
  await expectFits(page, page.getByText(process.message))
  await expect(page.getByRole('button', { name: 'Copy id' })).toBeVisible()
})

test('no list is wider than a phone with every column, and in a narrow window only the list scrolls', async ({ page }) => {
  test.slow() // it checks every list in two widths, which takes much longer than the other tests
  await signIn(page, administrator)
  await expect(page.getByRole('navigation', { name: 'Main' })).toBeVisible() // signed in
  // as if the user chose them; nothing is saved, because the tests share the administrator
  const addedColumns = ['Message', 'Created', 'Created by', 'Modified', 'Modified by', 'Id'] // each list ignores the ones that it doesn't have as an extra column
  await page.route('**/api/v1/me', async (route) => {
    const response = await route.fetch()
    const lists = ['entity-types', 'iso3166-countries', 'labels', 'people', 'processes', 'roles', 'users'].map((list) => ({ addedColumns, hiddenColumns: [], list }))
    await route.fulfill({ json: { ...((await response.json()) as object), preferences: { lists } }, response })
  })

  const addressesThatFit = ['/entity-types', '/labels', '/roles?deleted=Include'] // also with every column
  for (const address of ['/countries', '/entity-types', '/labels', '/people?deleted=Include', '/processes', '/roles?deleted=Include', '/users?deleted=Include']) {
    await page.setViewportSize({ width: 360, height: 720 })
    await page.goto(address)
    await expectFits(page, page.getByRole('table'))
    const lastColumn = address === '/entity-types' ? 'Id' : 'Created by' // nothing records who created an entity type
    await expect(page.getByRole('cell', { name: new RegExp(`^${lastColumn} `) }).first()).toBeVisible() // a card, with the label
    const heading = (await page.getByRole('heading', { level: 1 }).boundingBox())!
    expect((await page.getByRole('button', { name: 'Columns' }).boundingBox())!.y, address).toBeGreaterThanOrEqual(heading.y + heading.height) // next to it the heading can break inside a word
    await page.getByRole('button', { name: 'Columns' }).click()
    await expectFits(page, page.getByRole('group', { name: /^Columns of / }))
    await page.keyboard.press('Escape')

    await page.setViewportSize({ width: 870, height: 720 }) // just wide enough for a table
    await expect(page.getByRole('columnheader', { name: lastColumn, exact: true })).toBeVisible()
    expect(await page.evaluate(() => document.documentElement.scrollWidth - document.documentElement.clientWidth), address).toBe(0)
    if (!addressesThatFit.includes(address)) expect(await getListOverflow(page), address).toBeGreaterThan(0) // so there was something to scroll
    await expectAccessible(page)
  }
})

test('the lists show their column headers and no "Sort by" when they have enough room themselves', async ({ page }) => {
  await page.setViewportSize({ width: 1280, height: 800 })
  await signIn(page, administrator)
  await expect(page.getByRole('navigation', { name: 'Main' })).toBeVisible() // signed in

  await page.goto('/people')
  await expect(page.getByRole('columnheader', { name: 'Given name' })).toBeVisible()
  await expect(page.getByRole('combobox', { name: 'Sort by' })).toBeHidden()
  await page.goto('/users')
  await expect(page.getByRole('columnheader', { name: 'Username' })).toBeVisible()
  await expect(page.getByRole('combobox', { name: 'Sort by' })).toBeHidden()

  // the space of the list decides, not the window: here the menu is beside it
  await page.setViewportSize({ width: 800, height: 800 })
  await expect(page.getByRole('combobox', { name: 'Sort by' })).toBeVisible()
  await expect(page.getByRole('columnheader', { name: 'Username' })).toBeHidden()
})
