# Frontend

A minimal [React](https://react.dev) + TypeScript + [Vite](https://vite.dev) frontend: sign in, register, and show the current user and their own details, and lists of countries, users and people, which the api filters, sorts and divides into pages. People can be added, changed and deleted. Every page has its own address, with [React Router](https://reactrouter.com) in its declarative mode. It has no state management or component library, so a project can choose its own.

To add the pages of a new entity, follow [new-entity.md](../../new-entity.md#frontend).

Start the AppHost and open the address of the [BFF](../Bff/README.md), https://localhost:7077. Signing in and the api don't work with the address of the Vite dev server. See [development.md](../../development.md#keycloak) for the users to sign in with.

- [api.ts](src/api.ts) - sends requests to the api through the BFF, and turns error responses into an `ApiError`. The path determines the types of the parameters, the body and the result (see [below](#api-types)). `getListUrl` is the one for `ListPage`, for every list that is divided into pages and whose items have an `id` (`ListPath`). `putApi` sends a change with the `ETag` as `If-Match`, `deleteApi` deletes. A 412 means someone else changed the item, or the identity provider's values of the user changed, which the api applies at the start of a request
- [useApi.ts](src/useApi.ts) - loads data for a component, with its `ETag`; `set` replaces the data after a change (and cancels a load still running). The previous data is kept while other data is loaded, and `isCurrent` is false during that time
- [App.tsx](src/App.tsx) - decides what to show from the response of `/v1/me`: 401 sign in, 403 (not registered) register, any other error its message, otherwise the layout. The header links to the home page ("Desic") and to the profile. Signing in returns to the page that was opened ([loginUrl.ts](src/components/loginUrl.ts))
- [pages.tsx](src/pages.tsx) - the list of pages: address, component, and optionally a menu label and the permissions it needs (all of them). The menu, the routes and the permission check all read it, so **to add a page, add an entry here**. Every page component gets the same properties (`PageProps`: the user, whether there is a menu, and `onPersonSaved`)
- [Layout.tsx](src/components/Layout.tsx) - the menu (only the pages the user may see) and the page of the current address. A page without its permissions shows "No access" with the missing ones and sends no request, an unknown address "Page not found". Each page is wrapped in its own [ErrorBoundary](src/components/ErrorBoundary.tsx), so that the menu still works when a page fails and every page starts anew. After going to another page it moves the focus to the heading. At 700 px and narrower the menu is a row above the page
- [PageHeading.tsx](src/components/PageHeading.tsx) - the `h1` of every page, which is also the title of the browser tab. Use it instead of an `h1`
- [Breadcrumb.tsx](src/components/Breadcrumb.tsx) - the path above the heading of a page that is below another one, e.g. `People › Ada Lovelace`. Its links return to the pages above it
- [useFormPage.ts](src/useFormPage.ts) - **use it for every page with a form**. `close` returns to the page that opened the form, as a step back if that page is the previous one, so that no copies are left behind the back button. `open` shows another page in place of the form, e.g. the item that was added. Both do nothing when another page was opened in the meantime. It relies on the history state of the links (`PageState`): `listSearch`, the filters, order and page of the list, is passed along from page to page, so that the list can be shown again as it was, and a link to a form also passes `fromParent: true`. Both are missing after opening the address itself: the form is then replaced by the page above it, and the path links to the plain list
- [EditPage.tsx](src/components/EditPage.tsx) - **use it for every page that changes an item**. It loads the item with its `ETag`, shows the form given as its `children`, saves with that `ETag`, and returns with `useFormPage`. An error keeps the form with what was typed. "Reload" after a 412 starts the page anew, with the values and the version of now. `onSaved` is called with the saved item, also when another page was opened in the meantime
- [TextField.tsx](src/components/TextField.tsx) - an input with its label, an optional description and its error message, which screen readers read together. Use it for forms, see [Register.tsx](src/components/Register.tsx). `required` adds an asterisk to the label and lets the browser stop an empty value, except while the field is read-only, since there is nothing to fill in then
- [RequiredNote.tsx](src/components/RequiredNote.tsx) - "* Required", which explains the asterisk. Put it above the first field of every form with a required field. The stylesheet hides it while the form has none. Screen readers skip it and the asterisk, since they say at each field that it is required
- [SelectField.tsx](src/components/SelectField.tsx) - a dropdown with its label
- [ChoiceField.tsx](src/components/ChoiceField.tsx) - a text field that searches in a long list, with its label and error message. Only an entry of the list can be chosen, with the mouse or the keyboard; leaving the field without choosing keeps the value. The first entry is for no value, and `emptyText` is its text. `status` is shown in place of the entries, e.g. while they are loaded. Use `SelectField` for a short list
- [choices.ts](src/choices.ts) - the entries of a `ChoiceField` (`Choice`) and searching in them, and the ones for locales and time zones, made from the lists of the api, with their readable names. Only locales that the browser has a name and a date format for are offered. `withSaved` keeps a saved value that isn't in the list, such as an old name ("Asia/Calcutta"), until another one is chosen
- [PersonForm.tsx](src/components/PersonForm.tsx) - the form for a person's names, locale and time zone. Only the display name is required. It comes after the given and family name, and is suggested from them: it follows them until another one is typed, and again after it is emptied. When editing it only follows if the saved one is empty or exactly those names, and one from the identity provider never changes. Values from the identity provider are read-only, with the reason shown as description. The locale and time zone are chosen from lists of the api (`ChoiceField`). It asks for 1000 entries, which is all of them, and the other values can also be saved while a list is loaded or can't be loaded. `noValue` is how it says that there is none, e.g. "Same as my browser". Save and Cancel are disabled while saving, and stay so after it succeeded, since the form is then closed. After a 412 the form offers "Reload" (`onReload`), which loads the person again
- [ContactDetailsForm.tsx](src/components/ContactDetailsForm.tsx) - the form for the email addresses and phone numbers of a person: add, remove and choose the primary one of each list. A row can't be empty, so every row that can be edited is required. Values from the identity provider can't be removed or changed, but can be primary. Errors are shown at their row, and the form offers "Reload" (`onReload`) after a 412
- [PersonView.tsx](src/components/PersonView.tsx) - the values of a person, and a table each for their email addresses and phone numbers (with whether it is primary and verified, and its source), shared by the profile and the page of a person. The links to the pages with the forms are only shown when their addresses are given. Its `children` are shown in the row of its last link ("Edit contact details", else "Edit"), e.g. the "Delete person" button of `PersonDetails`. [personName.ts](src/components/personName.ts) is how a person is named (display name, else given and family name, else "Unnamed person"), and has `joinNames` for the suggestion in `PersonForm`
- [Profile.tsx](src/components/Profile.tsx) - the page `/profile`: [MyDetails.tsx](src/components/MyDetails.tsx), which shows the signed-in user's own details, and the account (username and permissions)
- [EditMyDetails.tsx](src/components/EditMyDetails.tsx) - the pages `/profile/edit` and `/profile/contact-details/edit` with the forms for the own details. They report the saved person, since the greeting shows its name
- [filters.ts](src/filters.ts) - the filters of a list, which are data: `{ kind: 'text', label: 'Name contains', property: 'NameContains' }`. The kinds are `text`, `number` (a whole number, 0 or more) and `yesNo`; which one follows from the type of the api's parameter. `property` is the api's parameter, and with a small first letter also the name in the address. State them as `FilterOf` the path of the list, so that a filter the api doesn't have for that path doesn't compile (the api itself ignores parameters it doesn't know)
- [useListParameters.ts](src/useListParameters.ts) - the filters, order and page of a list, kept in the address (`?nameContains=ada&hasUser=true&sort=-CreatedOn&page=2`, `-` is descending, several columns are separated by a comma), so that going back, reloading and sharing a link show the same list. Values equal to the default are left out and invalid ones are ignored. Each change is a step of the back button, except one that changes nothing, and a new filter or order starts at the first page. Used by `ListPage`. A list written without `ListPage` calls it with the columns the api can sort by (and how many it accepts at once) and its filters
- [ListPage.tsx](src/components/ListPage.tsx) - **use it for every new list**. A list states its heading and `name`, its `columns` (at least one with a `property` to sort by; the first one that has it is the order at the start), its `path` of the api, which the columns and the filters have to belong to, and optionally `filters` (see [filters.ts](src/filters.ts); without them there is no filter button), `cards` (see `Table`), `addPath` (the "Add" link next to the heading), `pageSize` and `maxOrderCount` (how many columns it can be sorted by at once, the most recently clicked one first). `ListPage` does the rest: the address with the filters, order and page ([useListParameters.ts](src/useListParameters.ts)), the filter button and the badges of the active filters, loading, errors with "Try again", the table with its caption, sorting and the pages. An empty list says why in place of the table: "No people match your filters", with a button to clear them, or "No people yet". A list that needs something very different is written without it
- [Table.tsx](src/components/Table.tsx) - a table of `columns` (label, the property the api sorts by if it can, and how to show the value of an item; a null value is an empty cell). In a list, `ListPage` gives it a caption and the sorting: the headers of columns with a property then sort when clicked. A table on another page has neither, and is named by its heading instead (`labelledBy`), see [PersonView.tsx](src/components/PersonView.tsx). Every element has its role written out, so that it stays a table for screen readers when the rows are shown in another way. `cards`: for a table whose columns don't fit on a phone. Each row then becomes a card (the first column is its title, the others show their label), and a list shows a `SortBy` instead of the column headers. This depends on the space of the page beside the menu, 600 px or less, not on the width of the window, because the menu is beside the page in a wider window and above it in a narrow one
- [ListLink.tsx](src/components/ListLink.tsx) - a link from a list to another page, which passes the list's filters, order and page along (`listSearch`, see `useFormPage.ts`), so that the page can return to the list as it was. `fromParent` is for a form that returns by a step back, as "Add"
- [DateTime.tsx](src/components/DateTime.tsx) - a moment in the format and time zone of the browser. **Show every date with it**
- [FilterButton.tsx](src/components/FilterButton.tsx) - the filter button of a list and the panel it opens. The panel changes one filter at a time and keeps the others: "Filter by" (only with several filters) starts with the first one. It puts the cursor in the value, and "Apply", or Enter in a text or number, uses it: nothing is requested while typing. It closes after applying, with Escape, with the button, and by clicking or tabbing anywhere else, which forgets what was typed. Its value follows the address, e.g. after going back
- [FilterBadges.tsx](src/components/FilterBadges.tsx) - a badge per active filter below the heading of a list, with a button that removes it, and "Clear all" when there are several
- [focusFilterButton.ts](src/components/focusFilterButton.ts) - the `ref` of the parts of a list that can disappear while they have the focus, such as the panel, the badges and the table. The focus then moves to the filter button
- [Countries.tsx](src/components/Countries.tsx) - a list that can be filtered, and sorted by one column: only its columns, its filters and a `ListPage`. Stays a table: its columns fit
- [Users.tsx](src/components/Users.tsx) - a list that can be filtered, and sorted by several columns: its columns, one of them without sorting (the api can't sort by name), its filters and a `ListPage` with `cards` and `maxOrderCount`. The page `/users` needs the permission `users.read`
- [People.tsx](src/components/People.tsx) - a list like the countries (filters, one-column sort), but with `cards`. Its names link, with a `ListLink`, to the page of the person, and it has "Add" next to the heading (`addPath`, only with `people.create`). The page `/people` needs the permission `people.read`
- [PersonDetails.tsx](src/components/PersonDetails.tsx) - the page `/people/{id}`: the values and contact details of a person, with links to change them, and a button to delete a person without a user (`people.delete`, after a question). The browser's back button returns to where it came from. "People" in the path and deleting go back to the list as it was, with its filters, order and page (`listSearch`, see `useFormPage.ts`), also for a person that was just added. After deleting, the list replaces this page in the history, so that going back doesn't open the deleted person, unless another page was opened before the api answered
- [EditPerson.tsx](src/components/EditPerson.tsx) - the pages `/people/{id}/edit` (`people.read` and `people.update`) and `/people/{id}/contact-details/edit` (also `people.read-contact-details`) with the forms for a person. They only report a saved person if it's the user's own one, since the greeting shows its name
- [AddPerson.tsx](src/components/AddPerson.tsx) - the page `/people/new` with the form for a new person, who is opened after saving. Needs the permissions `people.read` and `people.create`
- [SortBy.tsx](src/components/SortBy.tsx) - "Sort by" with a list of the columns that can be sorted and a button for the direction ("Ascending, change to descending" for screen readers), for lists with `cards`. It does what clicking a header does, so the first order changes and the earlier columns are kept. The stylesheet shows either this or the column headers
- [SortableHeader.tsx](src/components/SortableHeader.tsx) and [Pages.tsx](src/components/Pages.tsx) - the column headers (used by `Table`) and page buttons (used by `ListPage`) of the lists. Screen readers read the text between the page buttons after a change, e.g. "1-10 of 12"; for an empty list it is the reason, without the buttons. A page past the end (e.g. after deleting the only person of the last page, or in an old link) is replaced by the last one
- [ErrorMessage.tsx](src/components/ErrorMessage.tsx) - an error, with a "Try again" or "Reload" button when it can be loaded again (a 401 shows a link to sign in again instead). The button is removed when it works: the focus then moves to the heading of the page, unless the user has moved on to something else in the meantime
- [ErrorBoundary.tsx](src/components/ErrorBoundary.tsx) - shows a message instead of a blank page when a component fails to render. One is around everything below the header, and one around the page inside the layout
- [index.css](src/index.css) - the styles. The colors are defined once at the top, with their light and dark value (`light-dark()`), and the rules only use those variables. Buttons are outlined by default; `primary` (solid) is for the one main action of a page, `danger` (red) for deleting, and both work on `button` and `a.button`. Put a row of buttons in `<div className="actions">` so that they have space between them and wrap. `.content` is a container: `@container (max-width: 600px)` shows `.sort-by`, makes the filter panel as wide as the page, and turns `.cards` tables into cards. Long words break in text and in tables with `cards`, so that no page scrolls sideways on a phone; a table without `cards` has to fit

Permissions are only used to decide what to show. The api always checks them itself.

The router needs `useTransitions={false}` ([main.tsx](src/main.tsx) and [renderPage.tsx](src/test/renderPage.tsx)): by default it applies changes of the address with a delay, so a fast second click would still see the old address. Only a real browser notices when it is missing.

```powershell
npm run lint            # also finds e.g. a missing await, and outdated api types
npm run build
npm test                # all tests once
npm run test:watch      # runs the affected tests again after each change
npm run test:coverage   # also writes coverage/index.html
npm run test:e2e        # end-to-end tests, see below
```

When deployed, the [BFF](../Bff/README.md#deployment) serves the built files.

## Api types

[api-types.ts](src/api-types.ts) is generated from the api's OpenAPI document, so the build fails if the frontend uses something that the api doesn't have. Don't change it or [openapi.json](openapi.json) yourself. After changing the api:

1. Run the functional tests of the api (`OpenApiTests` is enough, it needs no database). One fails and updates `openapi.json`.
2. Run `npm run generate`, fix any errors shown by `npm run build`, and commit both files.

The workflow fails if either file is outdated.

## Packages

[.npmrc](.npmrc) protects against malicious npm packages. It applies to every npm command in this folder, also in the workflow and the Dockerfile:

- Packages can't run scripts when they are installed. If one really needs to, run its script yourself with `npm rebuild <package> --ignore-scripts=false`.
- Packages can't be installed from git, since those could run scripts anyway.
- New versions can only be installed 7 days after their release. For an urgent security fix use `npm install <package>@<version> --min-release-age=0`.

The workflow shows a warning if packages have known vulnerabilities (`npm audit`).

Commit changes to `package-lock.json`. The workflow installs exactly those versions (`npm ci`).

`openapi-typescript` only supports TypeScript 5 officially, but also works with 6. The `overrides` in [package.json](package.json) allow that, remove them once it's supported.

## Tests

The tests use [Vitest](https://vitest.dev) and [Testing Library](https://testing-library.com/docs/react-testing-library/intro), and are next to the code they test (`App.test.tsx`). They run in a simulated browser (jsdom), so they need neither the api nor Docker.

- Render at an address with `renderPage` ([renderPage.tsx](src/test/renderPage.tsx)), which also sets up the router.
- Test what the user sees and does: find elements by their role or label (`getByRole`, `getByLabelText`) and use `userEvent`. This also fails for elements that screen readers can't identify.
- Don't mock `api.ts` or `useApi.ts`. [MSW](https://mswjs.io) answers the requests instead: state the responses of a test with `server.use` (see [server.ts](src/test/server.ts)). Requests without one fail.

### End-to-end tests

The tests in [e2e](e2e) use [Playwright](https://playwright.dev) to control a real browser. They start the complete application with the AppHost (including Keycloak, so Docker is required), with the built frontend and a new Sqlite database. Your development database isn't used. Use them for what the other tests can't verify, e.g. signing in, and test everything else with the faster tests above.

Download the browser once, and again after updating Playwright:

```powershell
npx playwright install chromium
```

- Stop the AppHost first if it's running, since the tests need the same ports.
- `npm run test:e2e -- --ui` shows each step of the tests, and can run them again without restarting the application.
- After a failure, `npx playwright show-report` shows what happened, including a trace of every step. The workflow also runs these tests; download its `e2e-report` artifact, extract it and use `npx playwright show-report <folder>`.
- Import `test` from [test.ts](e2e/test.ts). It also fails a test when the Content-Security-Policy blocks something or the frontend has an unhandled error. Use `expectAccessible` for each new page, and `expectFits` in [narrow.spec.ts](e2e/narrow.spec.ts), which checks that it isn't wider than a phone (with the longest possible values).
- A login can only register once, so create a new one with `createLogin` (see [keycloak.ts](e2e/keycloak.ts)).
