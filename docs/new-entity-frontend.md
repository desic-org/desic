# Adding The Pages Of A New Entity
This is the last part of [Adding A New Entity](new-entity.md), with the same example: `Invoice`.

The pages of the entity, in the order that works best. Shared components do most of the work, so each file is short, except the form. What they do exactly is described in the [frontend's readme](../src/web/README.md) and the ones that it links to. The new files go in a folder of their own in `src/web/src`, named as the address of the pages (`invoices`), with each test next to the file that it tests. A part that isn't about an entity goes in `shared`, see [Folders](../src/web/README.md#folders).

## Api Types
[Generate the api types and rules](../src/web/README.md#api-types), and give the types the pages use a name in [api.ts](../src/web/src/api.ts):

```ts
export type Invoice = components['schemas']['Invoice']
export type InvoiceList = components['schemas']['ListInvoicesResult']
export type InvoiceOrderingProperty = components['schemas']['InvoicesOrderingProperty']
```

## List
A list is its columns, its filters and a [ListPage](../src/web/src/shared/lists/ListPage.tsx), which does the rest: loading, errors, sorting, pages, the filter button, what an empty list says, keeping the filters, order, page size and page in the address, and remembering the columns and the page size that the user chose for this list. Examples: [Countries.tsx](../src/web/src/countries/Countries.tsx) (the simplest), [Labels.tsx](../src/web/src/labels/Labels.tsx) (only to look at, with links), [Users.tsx](../src/web/src/users/Users.tsx) (sorted by several columns) and [People.tsx](../src/web/src/people/People.tsx) (with links and "Add").

```tsx
// invoices/Invoices.tsx
const columns: Column<InvoiceList['items'][number], InvoiceOrderingProperty>[] = [
  { label: 'Number', property: 'Number', value: (invoice) => <ListLink to={`/invoices/${invoice.id}`}>{invoice.number}</ListLink> },
  { label: 'Description', value: (invoice) => invoice.description }, // no property: the api can't sort by it
  createdColumn,
  createdByColumn,
  modifiedColumn,
  modifiedByColumn,
  idColumn,
]

const filters: FilterOf<'/v1/invoices'>[] = [
  { kind: 'text', label: 'Number contains', property: 'NumberContains' },
  { kind: 'yesNo', label: 'Paid', property: 'IsPaid' },
  ...createdFilters,
  ...modifiedFilters,
]

export function Invoices({ user }: PageProps) {
  return (
    <ListPage
      addPath={user.permissions.includes('invoices.create') ? '/invoices/new' : undefined}
      canReadDeleted={user.permissions.includes('invoices.read-deleted')}
      cards
      columns={columns}
      filters={filters}
      heading="Invoices"
      name="invoices"
      path="/v1/invoices"
    />
  )
}
```

- Use `cards` unless every row fits on a phone (360 px wide), also with the longest values. With it each row becomes a card when there is little room, and long words break. Without it neither happens, which is better for a few short columns, as in Countries.
- The list starts with the first column that can be sorted, ascending. State a `defaultOrder` for another start, e.g. the newest first: `defaultOrder={{ ascending: false, property: 'StartedOn' }}`, see [Processes.tsx](../src/web/src/processes/Processes.tsx). The api keeps its own default order, because the site always sends the order.
- `path` is the endpoint of the list, which has to be divided into pages, and has to allow 100 items at once (`MaximumAllowedCount` in its handler, also the default): the user can choose up to 100 per page. Columns and filters that it doesn't have don't compile. For the filters of the api see e.g. [Iso3166CountriesFilter.cs](../src/Application/Iso3166Countries/Iso3166CountriesFilter.cs).
- Add a filter for what people look for in this list, not for everything the api can filter by: some filters, such as the id, are only useful for integrations. Start with the one that is used most, because the filter panel opens with it. Without `filters` there is no filter button, except for a user with `canReadDeleted`. Don't build a search box or another control to filter with.
- End with the shared filters of the dates that the list shows, `createdFilters` and `modifiedFilters` ([filters.ts](../src/web/src/shared/lists/filters.ts)). Leave them out when they don't help anyone, e.g. for countries, which nearly all have the same dates.
- State `canReadDeleted` when the api of the list can return deleted items (the option `Deleted`), with the permission of this entity type; leave it out when it can't. Either mistake doesn't compile, but the permission of another entity type does. It also doesn't compile when the api can't sort by `DeletedOn`, or doesn't return `deleted` with each item: add these to the api first, otherwise a deleted item would say that it isn't. `ListPage` then adds the filters for deleted items and the column "Deleted" for a user who may see them. Never add `deletedFilters` to `filters` yourself: everyone would then get them, also without the permission.
- The `kind` of a filter follows from the type of the parameter in the api: `text` for a string, `number` for an integer (0 or more), `yesNo` for a boolean and `choice` for a fixed set of values (an enum in the api). A `choice` also needs its `choices`, each a value of the api with its text, and `offText`, the text for "not filtered", e.g. `{ kind: 'choice', label: 'Status', property: 'Status', offText: 'Any', choices: [['Draft', 'Draft'], ['Sent', 'Sent']] }`. A date with a time is a `dateTime`, and its name has to end with `OnMin` or `OnMax` (e.g. `PaidOnMin`, with the label "Paid from"): `Min` sends the first moment of the chosen day or minute and `Max` the last one. For a parameter with ids whose name ends with `Id`, use an `item`: one item of another list, which the user finds by typing a part of its name, e.g. `{ kind: 'item', label: 'Customer', property: 'CustomerId', search: customerSearch }`. Its `search` is like [roleSearch.ts](../src/web/src/roles/roleSearch.ts), and that list needs an order by the best match first (`NameMatch`). Only add the filter for a user who may also see that other list, as [Users.tsx](../src/web/src/users/Users.tsx) does. There is no kind yet for a date without a time, although `dateTime` compiles for it when its name ends the same way (the api then refuses it). The label of a filter is also the start of its badge, e.g. "Number contains: 2026".
- Show when an item was created and when it was last modified, if the entity has these dates, with the shared columns `createdColumn` and `modifiedColumn` ([dateColumns.tsx](../src/web/src/shared/lists/dateColumns.tsx)). Make them extra when they don't help most people, e.g. for countries, which nearly all have the same dates: `{ ...createdColumn, isExtra: true }`.
- Every list also has the shared extra columns: `createdByColumn` right after `createdColumn`, `modifiedByColumn` right after `modifiedColumn`, and `idColumn` last. An extra column (`isExtra`) is only shown for a user who chose it. Use it for your own columns that only a few people need, or that make the list too wide for the others.
- What the user chose is saved by the label of the column. So the labels of a list have to differ from each other and have at most 50 characters, and after changing one, that column is back to its default. The list is saved by its path of the api, so that has to be one part after the version, as `/v1/invoices`. The user can't hide the first column: it names the item, and links to it.
- `name` is used in sentences, such as "No invoices match your filters" and "No invoices yet".
- Link to the page of an item with `ListLink`, so that the page can return to the list as it was, and show every date with a time with `DateTime`, which uses the time zone and format of the user. Never put a date without a time in `new Date()` without formatting it in UTC: `new Date('1990-05-01')` is midnight in UTC, which shows April 30 in America. Show a phone number with `formatPhoneNumber` ([phoneNumbers.ts](../src/web/src/shared/forms/phoneNumbers.ts)).

## Pages
Add an entry per page to [pages.tsx](../src/web/src/app/pages.tsx), each once its component exists. Only the list has a `menuLabel`, and only the page of an item has an `entityType`: the `Key` of the entity type in [SystemEntityTypes.cs](../src/Domain/EntityTypes/SystemEntityTypes.cs), with which other pages can link to it. The menu is alphabetical and follows the order of this list, so put the pages of the entity together, where its menu label belongs. `/invoices/new` has to be before `/invoices/:id`, because that one fits this address too. The add and edit pages also need the permission to read, since they return to a page that shows the entity.

```tsx
  { path: '/invoices', Component: Invoices, menuLabel: 'Invoices', permissions: ['invoices.read'] },
  { path: '/invoices/new', Component: AddInvoice, permissions: ['invoices.read', 'invoices.create'] },
  { path: '/invoices/:id', Component: InvoiceDetails, entityType: 'invc', permissions: ['invoices.read'] },
  { path: '/invoices/:id/edit', Component: EditInvoice, permissions: ['invoices.read', 'invoices.update'] },
```

## Page Of An Item
Shows the values, with a link to each form that the user may open. Without an `ETag` the item can't be changed, so there is no link then either. [PersonDetails.tsx](../src/web/src/people/PersonDetails.tsx) is the example, also for a button to delete the item, which asks first with [useQuestion](../src/web/src/shared/items/useQuestion.tsx). Other records that belong to the item are shown with a [Table](../src/web/src/shared/lists/Table.tsx) that is named by its heading, as the contact details in [PersonView.tsx](../src/web/src/people/PersonView.tsx). When the user adds and removes them one by one, do that on this page: mark the changes first, and save them with one request, as the permissions in [RoleDetails.tsx](../src/web/src/roles/RoleDetails.tsx). Its parts ([useMarks](../src/web/src/shared/items/useMarks.ts), [useSaveMarks](../src/web/src/shared/items/useSaveMarks.ts), [ChangesBar](../src/web/src/shared/items/ChangesBar.tsx)) also take care of a change by someone else in the meantime, and of leaving the page. Link to another item, e.g. the person that an invoice is for, with an [ItemLink](../src/web/src/shared/items/ItemLink.tsx), which is only a link for a user who may see that page: `<ItemLink type="pers" id={invoice.personId}>{invoice.personName ?? 'View person'}</ItemLink>` (a person can be without a name, and a link needs a text).

```tsx
// invoices/InvoiceDetails.tsx
export function InvoiceDetails({ user }: PageProps) {
  const id = useParams().id!
  const { listSearch } = usePageState() // the filters, order, page size and page of the list
  const { data: invoice, error, etag, reload } = useItem('/v1/invoices/{id}', id, user.permissions.includes('invoices.read-deleted'))
  const linkState: PageState = { listSearch, fromParent: true }
  const name = invoice?.number ?? 'Invoice' // until it is loaded

  return (
    <section>
      <Breadcrumb items={[{ label: 'Invoices', to: `/invoices${listSearch ?? ''}` }]} current={name} />
      <PageHeading>{name}</PageHeading>
      {error && <ErrorMessage error={error} onRetry={reload} />}
      {invoice && (
        <>
          <DeletedNote item={invoice} />
          <dl>
            <dt>Description</dt>
            <dd>{invoice.description}</dd>
            <CreatedAndModified item={invoice} />
            <ItemId id={invoice.id} />
          </dl>
        </>
      )}
      {etag && !invoice?.deleted && user.permissions.includes('invoices.update') && (
        <div className="actions">
          <Link to={`/invoices/${id}/edit`} state={linkState} className="button">Edit</Link>
        </div>
      )}
    </section>
  )
}
```

Show when and by whom an item was created and last modified with [CreatedAndModified](../src/web/src/shared/items/CreatedAndModified.tsx), as in the example, if the entity has these dates. End with [ItemId](../src/web/src/shared/items/ItemId.tsx). Put a [CopyButton](../src/web/src/shared/CopyButton.tsx) behind any other value that people often need elsewhere, such as an email address.

If the api can also return a deleted item (the option `Deleted`), the page needs three things for it, as in the example. Nothing notices when one is forgotten, so test them:
- [useItem](../src/web/src/shared/items/useItem.ts) loads the item, and also a deleted one for a user with the permission to read deleted items of this entity type. It asks for that one separately, and only after a 404: the api logs every request for deleted items. `useItem` doesn't compile for an entity without this option, see below.
- A [DeletedNote](../src/web/src/shared/items/DeletedNote.tsx) at the top says that the item is deleted.
- The links and buttons to change or delete the item are only there when it isn't deleted (`!invoice.deleted`): a deleted item also has an `ETag`, but the api refuses every change of it with a 404.

For an entity [without deleted items](new-entity.md#without-deleted-items), load the item with `useApi` instead, and leave out the `DeletedNote`, see [LabelDetails.tsx](../src/web/src/labels/LabelDetails.tsx):

```tsx
  const { data: label, error, reload } = useApi(getUrl('/v1/labels/{id}', { path: { id } }))
```

When another item is always deleted together with this one, such as the user of a person, only link to it from a deleted item for a user who may also read deleted items of that type. Otherwise the link leads to "not found". See `canSeeUser` in [PersonDetails.tsx](../src/web/src/people/PersonDetails.tsx).

## Form
One form component for adding and editing, e.g. `InvoiceForm` (in `invoices/InvoiceForm.tsx`). No shared component does this part for you: start from [PersonForm.tsx](../src/web/src/people/PersonForm.tsx). It exports the type of the values it saves (`InvoiceValues` below, as `PersonValues`), and its properties are `name` (for screen readers), `onSave`, `onCancel`, and only when editing the `invoice` and `onReload`. It:
- uses a [TextField](../src/web/src/shared/forms/TextField.tsx) per value, with its `rules` from [api-rules.ts](../src/web/src/api-rules.ts) (`rules={CreateInvoice.number}`), a `patternText` when the value has a pattern (what the text has to look like, after the label, e.g. "can only have letters (a-z), digits, and . _ - between them"), and `check` for any other rule. The field then says what is wrong while typing (only what typing more can't solve) and after leaving it, with a message that names it, and the browser doesn't submit the form while a field has a problem. A pattern is for a complete text: the endings of [fieldProblems.ts](../src/web/src/shared/forms/fieldProblems.ts) are added to a text that can still become right, so the pattern has to match it with nothing, `a` or `@a` behind it. A pattern that doesn't (e.g. one that ends with digits, or has a fixed part like `^INV-\d{4}$`) gives its message too soon while typing. Then give `rules` without the pattern (`{ ...CreateInvoice.number, pattern: undefined }`) and check the pattern in `check`, as `PhoneNumberField` does with `readPhoneNumber`, or add an ending in fieldProblems.ts. `check` runs only for a text that isn't empty and that the rules accept. It returns a `FieldProblem` with its own text, which names the field like all messages do, and `isFinal` when typing more can't solve it (then it is shown while typing); see `findDuplicate` in [ContactDetailsForm.tsx](../src/web/src/people/ContactDetailsForm.tsx). The field removes spaces at the start and the end, and shows the api's error until what is sent for the field changes (spaces at the start or the end don't remove it), so the form only passes that error on. The form saves from `onSubmit` and has no `noValidate`, so the browser refuses a Save while a field has a problem, as `PersonForm` does. To choose from a fixed set use a [SelectField](../src/web/src/shared/forms/SelectField.tsx) for a short list (it doesn't show an error, since every entry is valid), and a [ChoiceField](../src/web/src/shared/forms/ChoiceField.tsx) to search in a long one. For a phone number use a [PhoneNumberField](../src/web/src/shared/forms/PhoneNumberField.tsx), as in [ContactDetailsForm.tsx](../src/web/src/people/ContactDetailsForm.tsx)
- gives each required value `required`, with a [RequiredNote](../src/web/src/shared/forms/RequiredNote.tsx) above the first field, and sends it as text, never as `null`: for `null` the api doesn't report the errors of the other values
- disables Save and Cancel while saving, and leaves them disabled after it succeeded, so that a fast second click doesn't save twice
- after an error keeps what was typed and moves the focus to the first field with an error, else to Save
- shows any other error below the buttons, with an [ErrorMessage](../src/web/src/shared/ErrorMessage.tsx), e.g. a 409 for a number that is taken. When the form refuses a Save itself, it hides the message of an earlier Save (`onInvalidCapture`, see `isRefused` in PersonForm.tsx). After a 412, when someone else changed the item, it offers "Reload" (`onReload`)

## Add Page
[useFormPage](../src/web/src/shared/forms/useFormPage.ts) returns to the right page after saving or cancelling. Example: [AddPerson.tsx](../src/web/src/people/AddPerson.tsx).

```tsx
// invoices/AddInvoice.tsx
export function AddInvoice() {
  const list = `/invoices${usePageState().listSearch ?? ''}` // as it was when Add was clicked
  const { close, open } = useFormPage(list)

  return (
    <section>
      <Breadcrumb items={[{ label: 'Invoices', to: list }]} current="Add" />
      <PageHeading>Add invoice</PageHeading>
      <InvoiceForm
        name="Add invoice"
        onSave={async (body) => {
          const invoice = await postApi('/v1/invoices', body)
          open(`/invoices/${invoice.id}`)
        }}
        onCancel={close}
      />
    </section>
  )
}
```

## Edit Page
[EditPage](../src/web/src/shared/forms/EditPage.tsx) loads the item, shows the form, saves with the `ETag` and returns. It needs an api that returns the `ETag` and requires it in `If-Match` (see [Updates](new-entity.md#updates)). Example: [EditPerson.tsx](../src/web/src/people/EditPerson.tsx).

```tsx
// invoices/EditInvoice.tsx
export function EditInvoice() {
  const id = useParams().id!
  const { listSearch } = usePageState()
  const parent = `/invoices/${id}`

  return (
    <EditPage<Invoice, InvoiceValues>
      heading="Edit invoice"
      parent={parent}
      path={(invoice) => (
        <Breadcrumb
          items={[
            { label: 'Invoices', to: `/invoices${listSearch ?? ''}` },
            { label: invoice?.number ?? 'Invoice', to: parent, state: { listSearch } },
          ]}
          current="Edit"
        />
      )}
      save={(body, etag) => putApi('/v1/invoices/{id}', { id }, body, etag)}
      url={getUrl('/v1/invoices/{id}', { path: { id } })}
    >
      {({ item, ...form }) => <InvoiceForm name="Edit invoice" invoice={item} {...form} />}
    </EditPage>
  )
}
```

## Buttons
A button, or a link with the class `button`, is outlined by default. Use `primary` only for the one main action of a page (Add, Save), and `danger` for deleting. Put buttons that belong together in a `<div className="actions">`. Colors only come from the variables at the top of [index.css](../src/web/src/index.css).

Only show a button or link that changes something to a user with its permission, from the `user` that the page gets (`PageProps`). It then also disappears by itself while the system is read-only. A button that needs no permission has to check `useSystemMode() === 'Normal'` itself, as [Profile.tsx](../src/web/src/profile/Profile.tsx) does. What is marked on the page itself but not saved yet stays when the system becomes read-only, and can still be undone, but nothing more can be marked: see [RolePermissions.tsx](../src/web/src/roles/RolePermissions.tsx). State `isForm` in the `ErrorMessage` of a form with text. See [The mode of the system](../src/web/README.md#the-mode-of-the-system).

A button is only an icon, without a word, when all three are true: nearly everyone knows the icon, it is right next to what it applies to, and a wrong click is easy to undo or the site asks first. The trash can that removes a row ([RemoveButton](../src/web/src/shared/items/RemoveButton.tsx)) is the example: it has the class `icon`, and its text in `aria-label` for screen readers and in `title` for the tooltip. Others are [CopyButton](../src/web/src/shared/CopyButton.tsx) and the cross that removes a filter ([FilterBadges](../src/web/src/shared/lists/FilterBadges.tsx)), which have a style of their own. Save, Cancel, "Add phone number" and "Delete person" keep their words.

## Tests
- Next to each component, with the responses of the api stated by the test. Only test what the component adds (its columns, filters, requests and permissions, and everything the form does), since the existing tests already cover the shared components. `ListPage` is covered by those of Countries, People and Users, so keep them. A list with `canReadDeleted` needs a test of its permission: that a user who may only read deleted items of another entity type has no filters for them, and that the api isn't asked for them, also with these filters in the address. Examples: [Users.test.tsx](../src/web/src/users/Users.test.tsx), [PersonDetails.test.tsx](../src/web/src/people/PersonDetails.test.tsx), [PersonForm.test.tsx](../src/web/src/people/PersonForm.test.tsx), [AddPerson.test.tsx](../src/web/src/people/AddPerson.test.tsx) and [EditPerson.test.tsx](../src/web/src/people/EditPerson.test.tsx).
- In [App.test.tsx](../src/web/src/app/App.test.tsx) add the addresses to the test that shows which permissions are missing. Also test a link to the new page from another one (an `ItemLink`), if there is one, with the key that the api returns: [pages.test.ts](../src/web/src/app/pages.test.ts) fails when the page of an item has no `entityType`, one that doesn't exist or one that another page has, but it can't notice the key of another entity type.
- In [App.systemMode.test.tsx](../src/web/src/app/App.systemMode.test.tsx) add every new page without a form to `hidden`, with the links and buttons that have to disappear while the system is read-only. It fails when a page is missing.
- End-to-end: open each new page in [pages.spec.ts](../src/web/e2e/pages.spec.ts) with `expectAccessible`, and at the width of a phone in [narrow.spec.ts](../src/web/e2e/narrow.spec.ts) with `expectFits`. Their database is new and has no invoices, so add one first with the add page. In `narrow.spec.ts` give it the longest possible values without spaces, as for the person there, otherwise a page that is too wide isn't noticed. If the site can't add one, let the test replace the answer of the api by one with these values (`page.route`), as for the labels there. Also add the list to the test with every column.

Finally add the new folder and its files to [Folders](../src/web/README.md#folders) in the frontend's readme.
