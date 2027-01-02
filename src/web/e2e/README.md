# End-to-end tests

The tests in this folder use [Playwright](https://playwright.dev) to control a real browser. They start the complete application with the AppHost (including Keycloak, so Docker is required), with the built frontend and a new Sqlite database. Your development database isn't used. Use them for what the other tests can't verify, e.g. signing in, and test everything else with the faster [tests](../README.md#tests) of the frontend.

Download the browsers once, and again after updating Playwright:

```powershell
npx playwright install chromium firefox
```

The tests use Chromium, unless `E2E_BROWSER` says otherwise. The workflow runs them in both browsers:

```powershell
$env:E2E_BROWSER = 'firefox'; npm run test:e2e; $env:E2E_BROWSER = $null
```

WebKit, the engine of Safari, isn't possible yet: some tests need changes for it (e.g. there Tab skips links), and on Windows it has no date fields.

- The tests choose free ports and use their own database (see [run.ts](run.ts)), so they can run while an AppHost is running, and in several checkouts at the same time. Each run needs about 3.5 GB of memory. Start only one run at a time in the same checkout, since the built frontend and the report have a fixed folder.
- Stop an AppHost of the same checkout first if you changed C# code after it started. Windows doesn't let the build replace files that are in use, so the application doesn't start, and the tests fail, sometimes only after 5 minutes.
- Two tests run at the same time (`workers` in [playwright.config.ts](../playwright.config.ts)), so that simultaneous runs stay within the time limits.
- `npm run test:e2e -- --ui` shows each step of the tests, and can run them again without restarting the application.
- After a failure, `npx playwright show-report` shows what happened, including a trace of every step. The workflow also runs these tests; download its artifact `e2e-report-chromium` or `e2e-report-firefox`, extract it and use `npx playwright show-report <folder>`.
- Import `test` from [test.ts](test.ts). It also fails a test when the Content-Security-Policy blocks something or the frontend has an unhandled error. Use `expectAccessible` for each new page, and `expectFits` in [narrow.spec.ts](narrow.spec.ts), which checks that it isn't wider than a phone (with the longest possible values). A list is checked itself too, because it can scroll inside the page.
- The tests run at the same time with the same administrator, and one of them changes that user's time zone. So don't expect a time on a page, or the administrator's own details, in another test. Only save preferences (also the columns or page size of a list) as a new user (`register`), otherwise the other tests see them too. Another one deletes the user and person that it added, so don't open just any item of a list: filter it first, e.g. by the name of a person of the test data.
- A login can only register once, so create a new one with `createLogin`, or with `register`, which also signs in and registers (see [keycloak.ts](keycloak.ts)). For a user who doesn't sign in use `createUser` ([test.ts](test.ts)), which asks the api, since the site can't add one.
- Only [system-mode.spec.ts](system-mode.spec.ts) changes the mode of the system, because every other test then fails. It is a project of its own in [playwright.config.ts](../playwright.config.ts), which runs after all others, and is skipped when one of them fails. `npm run test:e2e -- --project system-mode --no-deps` only runs these tests.
