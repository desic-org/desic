# Frontend

A minimal [React](https://react.dev) + TypeScript + [Vite](https://vite.dev) frontend: sign in, register, and show the current user and their own details, and lists of countries, users and people, which the api searches, sorts and divides into pages. People can be added, changed and deleted. It has no router, state management or component library, so a project can choose its own.

Start the AppHost and open the address of the [BFF](../Bff/README.md), https://localhost:7077. Signing in and the api don't work with the address of the Vite dev server. See [development.md](../../development.md#keycloak) for the users to sign in with.

- [api.ts](src/api.ts) - sends requests to the api through the BFF, and turns error responses into an `ApiError`. The path determines the types of the parameters, the body and the result (see [below](#api-types))
- [useApi.ts](src/useApi.ts) - loads data for a component, with its `ETag`; `set` replaces the data after a change (and cancels a load still running)
  `putApi` sends a change with the `ETag` as `If-Match`, `deleteApi` deletes. A 412 means someone else changed the item, or the identity provider's values of the user changed, which the api applies at the start of a request
- [App.tsx](src/App.tsx) - decides what to show from the response of `/v1/me`: 401 sign in, 403 (not registered) register, otherwise the home page
- [TextField.tsx](src/components/TextField.tsx) - an input with its label, an optional description and its error message, which screen readers read together. Use it for forms, see [Register.tsx](src/components/Register.tsx)
- [PersonForm.tsx](src/components/PersonForm.tsx) - the form for a person's names, locale and time zone. Values from the identity provider are read-only, with the reason shown as description. After a 412 the form offers "Reload" (`onReload`), which loads the person again
- [ContactDetailsForm.tsx](src/components/ContactDetailsForm.tsx) - the form for the email addresses and phone numbers of a person: add, remove and choose the primary one of each list. Values from the identity provider can't be removed or changed, but can be primary. Errors are shown at their row, and the form offers "Reload" (`onReload`) after a 412
- [PersonView.tsx](src/components/PersonView.tsx) - the values of a person and their email addresses and phone numbers, shared by the two components below. [personName.ts](src/components/personName.ts) is how a person is named (display name, else given and family name, else "Unnamed person")
- [MyDetails.tsx](src/components/MyDetails.tsx) - shows and edits the signed-in user's own details
- [Countries.tsx](src/components/Countries.tsx) - a list that can be searched, and sorted by one column
- [Users.tsx](src/components/Users.tsx) - a list that can be sorted by several columns, the most recently clicked one first. Only shown with the permission `users.read`
- [People.tsx](src/components/People.tsx) - a list like the countries (search, one-column sort) whose names can be chosen. Only shown with the permission `people.read`
- [PersonDetails.tsx](src/components/PersonDetails.tsx) - the chosen person, shown instead of the list: change the values (`people.update`), the contact details (also `people.read-contact-details`) and delete a person without a user (`people.delete`, after a question). There is no router: the browser's back button leaves the page, "Back to the list" shows the list again, which loads again from the first page without its search and order
- [CreatePerson.tsx](src/components/CreatePerson.tsx) - the button and form for a new person. Only shown with the permission `people.create`
- [SortableHeader.tsx](src/components/SortableHeader.tsx) and [Pages.tsx](src/components/Pages.tsx) - the column headers and page buttons of the lists
- [ErrorBoundary.tsx](src/components/ErrorBoundary.tsx) - shows a message instead of a blank page when a component fails to render

Permissions are only used to decide what to show. The api always checks them itself.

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
- Import `test` from [test.ts](e2e/test.ts). It also fails a test when the Content-Security-Policy blocks something or the frontend has an unhandled error. Use `expectAccessible` for each new page.
- A login can only register once, so create a new one with `createLogin` (see [keycloak.ts](e2e/keycloak.ts)).
