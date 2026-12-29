# Frontend (src/web)

React 19, TypeScript and Vite. The folders, the shared parts and the reasons are in `README.md` here, and in the ones of `src/shared/lists`, `src/shared/items`, `src/shared/forms` and `e2e`. For the pages of a new entity follow `docs/new-entity-frontend.md`.

## Where Things Go

- Every page has its own address (React Router). The pages, with their menu entry and permissions, are listed in `src/app/pages.tsx`: add a page there.
- Every entity with pages has a folder in `src`, named as their address (`people`), with each test next to the file that it tests.
- Parts that aren't about an entity are in `shared` (`lists`, `items`, `forms`, `dates`, `preferences`). It never imports an entity or `app`, except in tests.
- What is around the pages is in `app`, and the page to change the mode of the system in `system`.

## Api

- Call the Api only through `src/api.ts` (`/api/...` on the BFF). Login is a link and logout a form, not `fetch`.
- `src/api-types.ts` (types) and `src/api-rules.ts` (lengths and patterns of texts) are generated from `openapi.json`, so don't edit them. After changing the endpoints or models of the Api, run `OpenApiTests` (functional; fails once and updates `openapi.json`), then `npm run generate`.
- Store nothing in the browser. `localStorage` only has a copy of the theme and the main color, for `public/theme.js`, which sets them before the page is visible.
- `.npmrc` blocks install scripts, packages from git and versions released less than 7 days ago. Don't work around it without asking.

## Lists

- Build a list with `ListPage`. Never build a search box or another control to filter with.
- State the filters as data (`filters`), ending with the shared ones of the dates that the list shows by default (`...createdFilters, ...modifiedFilters`), which are all behind one filter button.
- Show these dates with the shared columns (`createdColumn`, `modifiedColumn`). Every list also has the shared extra columns (`idColumn`, and `createdByColumn` and `modifiedByColumn` when the api returns who did it), which only show when the user chose them (`isExtra`).
- The chosen columns are saved by their label, so the labels of a list have to differ.
- To filter by an item of another list (e.g. a role) use the kind `item`, by its id and never by its name, which can change. Only for a user who may see that other list.
- A list whose api can return deleted items states `canReadDeleted` (whether the user has the permission). `ListPage` then adds the filters and the column for them, so never add those yourself.

## Page of an Item

- The page (`/people/:id`) states the key of its entity type in `pages.tsx` (`entityType`).
- Show when and by whom the item was created and modified with `CreatedAndModified`, if it has these dates, and its id as the last row with `ItemId`.
- Put a `CopyButton` behind a value that people often need elsewhere, e.g. an email address.
- If the item can be deleted, load it with `useItem` (which also finds a deleted one, for a user with the permission), show a `DeletedNote`, and offer nothing to change a deleted one.
- Link to an item with `ItemLink`, except from its own list (`ListLink`).

## Forms and Changes

- Use `EditPage` for changing an item, and `useFormPage` for any other page with a form that closes after saving (`SingleFieldForm` for one text).
- Ask before deleting something with `useQuestion`, and before leaving a page with changes that aren't saved with `useLeaveQuestion`.
- Changes that belong together, e.g. of the access of a user, are marked first and saved with one request: `useMarks` for each list, `useSaveMarks`, `MarkButton` in the rows, `MarkChoice` to add something, and `ChangesBar`. `UserAccess` is the example.
- Mark a required field with `required` on its `TextField`, and put a `RequiredNote` above the first field of the form.
- Give every text field that can be changed its `rules` from `src/api-rules.ts`, and a `patternText` when it has a pattern. Read-only fields need none, and `PhoneNumberField` checks a phone number itself.
- To choose from a list use `SelectField` when it is short and `ChoiceField` when it is long, with a `search` (`ChoiceSearch`, e.g. `roleSearch`) when it is a list of the api that can have any number of items. Never leave out what is already given, but pass it as `given`: otherwise Enter chooses the next one.
- Enter a phone number with `PhoneNumberField` and show it with `formatPhoneNumber`. In the api it is always complete (`+442079460958`).

## Buttons and Colors

- Buttons are outlined, unless they have the class `primary`, which is only for the one main action of a page (`danger` for deleting).
- A button is only an icon when nearly everyone knows it, it is right next to what it applies to, and a wrong click is easy to undo or the site asks first (the trash can of a row, `RemoveButton`). All other buttons have a word.
- Use only the variables at the top of `index.css` for colors, otherwise they don't follow the theme and the main color.

## Preferences

What the user chose (the theme and the main color, and the columns and page size of each list) is saved in the api and comes from the context `Preferences` (`shared/preferences`). A choice is visible right away and saved in the background, so never save one with a button or in another way.

## Permissions and the Mode of the System

- Permissions only decide what to show. The Api always checks them itself.
- The mode comes from the header `System-Mode` (`useSystemMode`). While the system is read-only there is a banner, and while it is down a page instead of everything else (`Down`).
- While it is read-only the pages get a user with only the permissions whose action starts with `read`, and `system.manage-mode` to switch back (`withoutChanges`). So **a button without a permission has to check the mode itself**.
- An open form never disappears, and says that nothing was saved (`isForm` of `ErrorMessage`). While the system is down it stays in the page, hidden. So the page for down only loads the status, never `/v1/me`, and only `App` loads the status.

## Tests

- Vitest, Testing Library and MSW in jsdom, next to the code and not part of `dotnet test`.
- Find elements by role or label. State the answers of the api with `server.use`, and don't mock `api.ts` or `useApi.ts`.
- The end-to-end tests (`e2e`, Playwright) run against the AppHost with the built frontend (`Frontend:UseBuiltFiles`), real Keycloak and a new Sqlite database, on free ports, so several checkouts can run them at the same time. Only use them for what the other tests can't verify.
