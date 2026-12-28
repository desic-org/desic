# Adding A New Entity
This guide will cover some important steps but it is not necessarily comprehensive.

Nonexistent example entity used for this guide: `Invoice` with pluralization `Invoices`

Which parts you need depends on the entity:

| Part                                                                      | When                                                              | If it is only to look at (the api and the site can't change it)                      |
|---------------------------------------------------------------------------|-------------------------------------------------------------------|--------------------------------------------------------------------------------------|
| From [Domain Project](#domain-project) to [Execute Tests](#execute-tests) | A new entity. One that already has a table only needs new [log events](#log-events) | No difference                                                      |
| [Permissions](#permissions)                                               | Always                                                            | Only `Read`, without `ReadDeleted`, see [Without Deleted Items](#without-deleted-items) |
| [Updates](#updates)                                                       | If it can be edited                                               | Skip it                                                                              |
| [Entity Use Cases](#entity-use-cases)                                     | Always                                                            | Only the list and the single item, see also [Without Deleted Items](#without-deleted-items) |
| [OpenAPI Texts](#openapi-texts)                                           | Always                                                            | Say in the text of the controller that nothing can be changed                        |
| [Frontend](#frontend)                                                     | If it gets pages                                                  | Skip [Form](#form), [Add Page](#add-page), [Edit Page](#edit-page) and [Buttons](#buttons) |

[Labels](src/Application/Labels) are the example of an entity that is only to look at, with their [pages](src/web/src/labels).

## Domain Project

### System Entity Type
In [SystemEntityTypes.cs](src/Domain/EntityTypes/SystemEntityTypes.cs) add a system entity type following the uniqueness instructions and also add it to the `All()` method.

```c#
    // append to the other existing system entity types (where XXX is the next sequential value)
    public static readonly SystemEntityType Invoice                        = new(Id: new("00000XXX-0000-8000-8000-000000000000"), Key: "invc", Name: nameof(Invoice));
```

```c#
    internal static IEnumerable<SystemEntityType> All()
    {
        // append to end of method
        yield return Invoice;
    }
```

### Domain Namespace/Folder
Add a top level folder/namespace for the entity (plural): `Desic.Domain.Invoices`

### Domain Entity 
Add a class to the namespace that inherits (not necessarily directly) from `BaseEntity`. More likely it will inherit from one of its children: `CreatableEntity`, `ModifiableEntity`, `SoftDeletableEntity` 

```c#
namespace Desic.Domain.Invoices;

public class Invoice : SoftDeletableEntity, IStaticEntityType
{
    public static SystemEntityType ClassEntityType => SystemEntityTypes.Invoice;
    public override SystemEntityType SystemEntityType => ClassEntityType;

    // add desired properties
    public required string Number { get; set; }
    public required string Description { get; set; }
    // ...

    // add desired constants
    public const int MaxLengthNumber = 20;
    public const int MaxLengthDescription = 200;
    // ...
}
```

### Read-only
While the system is read-only (see [CLAUDE.md](CLAUDE.md), Read-only and down) nothing of an entity can be saved, and it needs nothing for that. Almost no entity should be an exception: apart from the mode itself (`SystemStatus`), only what a user chose for themselves and nothing else depends on, such as `UserAppearance`. Implement `ISavedWhileReadOnly` for such an entity, and add it to the list in `SavedWhileReadOnlyTests`.

### Dates
A date with a time (`DateTime`, e.g. when something was paid) is always in UTC, in the database and in the api, also for integrations. The exception is a date in an address, such as a filter: it can have any offset, and the api converts it to UTC (see [Dates](src/Api/README.md#dates)). For people, only the frontend converts a date, to the time zone of the user. It also converts a day and time that someone chooses, e.g. in a filter, to a moment in UTC (`toMoment` in [moments.ts](src/web/src/shared/dates/moments.ts)). A date without a time (`DateOnly`, e.g. a date of birth) is never converted, not even in the frontend.

- End the name of both with `On`, e.g. `PaidOn`.
- Saving a `DateTime` that isn't marked as UTC fails, and so does comparing a column to one (see `SetUtcValueConverterForAllDateTimeProperties`). The current time comes from `TimeProvider.GetUtcNow().UtcDateTime`.
- Compare the column itself. Nothing checks `DateTime.Now` inside a query, or with Sqlite a value that is compared to a calculated date, such as `PaidOn.Date`.
- The columns have no time zone: everything in them is UTC, so there is nothing to store. Loading a column marks the date as UTC. A date that is calculated in the query, or read with `SqlQuery`, isn't marked, so the code has to do that itself.
- A date with a time in an address (a filter, or part of the route) works by itself: [UtcDateTimeModelBinder](src/Api/Common/UtcDateTimeModelBinder.cs) converts it to UTC, and refuses any other notation and a date without an offset. The parameter has to be a `DateTime`, not a `DateTimeOffset`: that one silently takes the time zone of the server when there is no offset.
- No endpoint accepts a date with a time in a body yet. The first one that does has to convert the date to UTC, and refuse a date without an offset. Without that, `2026-12-09T15:05+01:00` becomes the local time of the server, and saving it fails.
- The exception is a future appointment that people agree on in local time, e.g. "9:00 in Amsterdam". Store it as the local date and time with the name of the time zone. In UTC alone it would move when the country changes its rules.

## Application Project

### IApplicationDbContext
In [IApplicationDbContext.cs](src/Application/Common/Interfaces/IApplicationDbContext.cs) add an alphabetized named (plural) `DbSet<T>` property for the entity.

```c#
    // alphabetize this in the file
    DbSet<Invoice> Invoices { get; }
```

### Log Events
In [LogEvents.cs](src/Application/Common/LogEvents.cs) in the section of the file with all of the entity regions append a new region for the entity specifying at least the entity's constant integer start value which would reference the start value of the directly prior entity.

```c#
    #region Invoices
    internal const int StartInvoices                        = StartXXX + OffsetEntity;
    // optionally add any desired categorized log events
    public const int CreateInvoice                          = StartInvoices + OffsetCreate;
    //...
    #endregion
```

## Application Unit Tests Project

### TestApplicationDbContext
In [TestApplicationDbContext.cs](test/Application.Tests.Unit/TestApplicationDbContext.cs) add an alphabetized named (plural) `DbSet<T>` property for the entity.

```c#
    // alphabetize this in the file
    public DbSet<Invoice> Invoices { get; set; }
```


## Infrastructure Project - Data Folder/Namespace

### Entity Configuration - Persistence Information
Add a class to the `Desic.Infrastructure.Data.Configurations` namespace defining the persistence information (e.g. database table definition).

```c#
namespace Desic.Infrastructure.Data.Configurations;

internal class InvoiceConfiguration(DatabaseFacade databaseFacade) : IEntityTypeConfiguration<Invoice>
{
    private readonly DatabaseFacade _databaseFacade = databaseFacade;

    public void Configure(EntityTypeBuilder<Invoice> builder)
    {
        var schema = _databaseFacade.SupportsSchemas() ? ApplicationDbContext.AppSchema : null;
        builder.ToTable(nameof(ApplicationDbContext.Invoices), schema); // note: ApplicationDbContext.Invoices won't resolve until the subsequent step
        var columnOrder = builder.ConfigureSoftDeletableEntity(_databaseFacade);
        builder.Property(x => x.Number).IsRequired().HasMaxLength(Invoice.MaxLengthNumber).HasColumnOrder(++columnOrder);
        builder.Property(x => x.Description).IsRequired().HasMaxLength(Invoice.MaxLengthDescription).HasColumnOrder(++columnOrder);
        // other desired properties
        builder.HasIndex(x => x.Number).IsUnique();
        builder.HasIndex(x => x.Description).IsUnique(false);
        // other keys/indexes/constraints/...
    }
}
```

Note that `ConfigureSoftDeletableEntity` also adds a named global query filter (`QueryFilters.SoftDelete`, with its own name for every entity), so soft deleted rows are excluded from queries by default. Queries that must include them (e.g. uniqueness checks, seeding) can use `IgnoreSoftDeleteFilter()`. That only applies to the table that it is called on, another table in the query needs its own call. A query that reads the same table twice ignores the filter for both, even when only a subquery asks for it, so add `DeletedOn == null` to the other one. Never use `IgnoreSoftDeleteFilter()` in a query that decides access, unless that refuses deleted records itself. A use case returns deleted items only through `WithDeleted`, which checks the permission, or together with an item that was found that way (see [Entity Use Cases](#entity-use-cases)). [DeletedItemsQueriesTests](test/Application.Tests.Unit/Authorization/DeletedItemsQueriesTests.cs) has a list of every use of both, and fails until a new one is added to it with the reason why it is safe. Removing such an entity (`DbSet.Remove`) soft deletes it on save, only `ExecuteDelete` really deletes. Foreign keys to it should use `DeleteBehavior.ClientNoAction`, otherwise the removal fails while related records are being tracked (see `UserRoleConfiguration`). A unique index also covers soft deleted rows, unless it has the filter `EntityTypeBuilderExtensions.NotDeletedIndexFilter` (see `RoleConfiguration`).

A name that has to be unique whatever its capitals, like a username, gets `.UseCollation(_databaseFacade.CaseInsensitiveCollation())` on its property (see `RoleConfiguration`). Its unique index and every `==` in a query then ignore capitals on every database, with Sqlite only those of A to Z. Say in the text of its filter that capitals don't make a difference. Two rules:
- Never use `ToLower()` to compare an exact value in a filter: that reads the whole index instead of looking the value up.
- Don't combine or compare such a name with other text in a query, e.g. `x.DisplayName ?? x.Username`, `x.DisplayName == x.Username`, joining both with `+`, or a `Union` or `Concat` of both. SQL Server refuses it ("Cannot resolve the collation conflict") and Sqlite doesn't, so only the tests with SQL Server notice. Select both and combine them in C#, or sort by one after the other.

All other text counts capitals, on every database: `ApplicationDbContext` sets the collation for every property of the type `string`, so there is nothing to configure, with two exceptions:
- A value that must match exactly, such as a permission or an id from another system, gets `.UseCollation(_databaseFacade.CaseSensitiveCollation())` (see `UserIdentityConfiguration`), because SQL Server treats a few different characters as equal otherwise (`ß` and `ss`). Don't combine or compare it with other text in a query either.
- An enum that is stored as text isn't a `string` property, so it needs `.UseCollation(_databaseFacade.TextCollation())` itself.

Use batches when a query with a list of texts (`names.Contains(x.Name)`) has more than about 2,000 values in total, other lists included. EF Core then sends the lists in another way, and SQL Server gives the same error as above, whatever the collation of the column.

### ApplicationDbContext
In [ApplicationDbContext.cs](src/Infrastructure/Data/ApplicationDbContext.cs)
- Add an alphabetized named (plural) `DbSet<T>` for the entity
- Add an alphabetized line to configure the entity in the `OnModelCreating` method using the configuration class created above, e.g. `InvoiceConfiguration`

```c#
    // alphabetize this in the file
    public DbSet<Invoice> Invoices { get; set; }

    //...

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        base.OnModelCreating(modelBuilder);
        if (Database.SupportsSchemas()) modelBuilder.HasDefaultSchema(AppSchema);
        // alphabetized entity configurations
        // ...
        modelBuilder.ApplyConfiguration(new InvoiceConfiguration(Database)); // <==== new line added
        // ...
        modelBuilder.SetConcurrencyTokenForAllVersionedEntities();
        modelBuilder.SetUtcValueConverterForAllDateTimeProperties();
    }
```

### Seedability
For records that come from a file in the repository, and that nobody edits. `IanaTimeZones` is the example, also for referring to another seeded table. `Iso3166Countries` is the one for a csv file with a header row.

- Entity: inherit from `SeedableSoftDeletableEntity`.
- Configuration ([example](src/Infrastructure/Data/Configurations/IanaTimeZoneConfiguration.cs)): use `RefSchema`, where the database user of the api can only read, `ConfigureSeedableSoftDeletableEntity`, and a unique index on the value that identifies a record in the file.
- In a folder below [Data](src/Infrastructure/Data/IanaTimeZones): the file as it was downloaded, the class that reads it, the seeder, and a readme with the source, the version and how to update it. Add the file to [Infrastructure.csproj](src/Infrastructure/Infrastructure.csproj) as an `EmbeddedResource`.
- The seeder skips a table that already has records, unless the method is `Full`, as in the DbUpdater. Then it inserts new records, updates the changed ones, soft deletes the ones that are no longer in the file, and restores the ones that returned.
- Add a seed event to `LogEvents`, the options to [SeedApplicationDatabaseOptions.cs](src/Infrastructure/Data/SeedApplicationDatabaseOptions.cs), and the seeder to [DependencyInjection.cs](src/Infrastructure/DependencyInjection.cs) and to [ApplicationDatabaseSeeder.cs](src/Infrastructure/Data/ApplicationDatabaseSeeder.cs), after the tables that it refers to. It runs in the transaction of the `ApplicationDatabaseSeeder`, so never start one in a seeder.
- Tests: the seeder, the file (its count, that the values are unique and fit, and that what they refer to exists), and add the table to `ApplicationDatabaseSeederTests`, `DependencyInjectionTests`, `MigrationAndSeedingTests` (for each provider) and `DbUpdaterTests`. Also add the seeder to the lists in [UncheckedChangesTests](test/Application.Tests.Unit/SystemStatuses/UncheckedChangesTests.cs) (for `ExecuteUpdate`) and [DeletedItemsQueriesTests](test/Application.Tests.Unit/Authorization/DeletedItemsQueriesTests.cs) (for `IgnoreSoftDeleteFilter`), which fail until then.

## Compile Solution
At this point, if everything was done correctly, the solution should hopefully compile.

## New Migration
If a non-development environment doesn't exist yet, can simply run [migrations-squash-all.ps1](tools/migrations-squash-all.ps1). This will delete and re-create the `Initial` migration, so any existing local development databases need to be deleted afterward. However once migrations are actually in use, a new migration would be needed. Choose a mostly unique name for the migration, e.g. `InvoiceEntityAdded` and execute each of the following commands (for all supported providers) from a terminal in the top level solution directory. See [migrations.md](migrations.md) for more information.

```
dotnet ef migrations add InvoiceEntityAdded --no-build --context ApplicationDbContext --project ./src/Infrastructure.Data.Sqlite
dotnet ef migrations add InvoiceEntityAdded --no-build --context ApplicationDbContext --project ./src/Infrastructure.Data.SqlServer
```

This should make changes in the `Migrations` folder/namespace inside all of the projects referenced in the commands above.

## Execute Tests
Execute all tests to make sure there aren't any outstanding issues. Can also manually execute the DbUpdater application against a local database server to create the database and view the table for the entity that was created.

## Permissions
Every endpoint must state who can call it, so before adding any for the entity add its permissions to [Permissions.cs](src/Domain/Authorization/Permissions.cs), including `Descriptions`, which says in a few words what each one allows, for the people who give it to others. Separate reading from making changes, and don't rename or reuse a value once it is in use since the values are stored in the database. Only the name of a permission to look at something starts with `read` after the dot (`invoices.read-deleted`), and such a permission never allows a change: while the system is read-only, the pages of the frontend only get these.

```c#
    // alphabetize this in the file
    public static class Invoices
    {
        public const string Create = "invoices.create";
        public const string Delete = "invoices.delete";
        public const string Read = "invoices.read";
        public const string ReadDeleted = "invoices.read-deleted"; // deleted invoices, in addition to Read
        public const string Update = "invoices.update";
    }
```

`ReadDeleted` is for a `SoftDeletableEntity`, and is always `<the part of the path after /v1/>.read-deleted` (e.g. `purchase-orders.read-deleted`), which a test verifies.

Then require them on the controller actions:

```c#
    [HttpPost]
    [RequirePermission(Permissions.Invoices.Create)]
```

Administrators have new permissions automatically, other users need to be given them (directly or through a role). Also add each endpoint to [PermissionTests.cs](test/Api.Tests.Functional/PermissionTests.cs), which verifies that it requires its permission. A list with the option `Deleted` gets two more lines there, for `?Deleted=include` with `ReadDeleted` and with `Read`, because both are needed. A single item gets one with `?Deleted=include` and `ReadDeleted`, with the id of a deleted item if the seeded data has one, otherwise of any item. Rules that depend on the record (e.g. only the user's own records) belong in the use case's handler.

## Updates
If the entity can be edited, implement `IVersioned` (a `Guid Version` property) so that nobody can unknowingly overwrite someone else's change. The version is configured as a concurrency token and set on save automatically. Use `User` as a guide: [UpdateUserRequestHandler](src/Application/Users/Update/UpdateUserRequestHandler.cs) for the use case, and [UsersController](src/Api/Controllers/V1/UsersController.cs) for returning the version in the `ETag` header and requiring it in the `If-Match` header. The version only covers the entity's own record, so don't return an `ETag` for a model that also contains other records that the update can change, unless the version covers those too. A model with child records may return an `ETag` only if every change to a child record also saves the parent, so the parent's version covers it: `Person` is the example (its email addresses and phone numbers are `IPersonDetail`s, which `AuditingInterceptor` refuses to save without a change to their person), and so is `Role` with its permissions (`IRoleDetail`). When child records also have endpoints of their own that need no `If-Match`, as the permissions of a role do, requests at the same moment would fail on the version of the parent, so let them try again: see [RolePermissionChanges](src/Application/Roles/RolePermissionChanges.cs). The one exception is the access of a user, which has a calculated version instead of the one of the user ([UserAccessQueries](src/Application/Users/Access/UserAccessQueries.cs)), because not everyone who sees a user may know when their access changes. Such a version isn't checked by the save, so don't use it for anything else without a reason like that. Values shown from other records that this endpoint can't change are no problem (the `displayName` of a user, which is the person's): they may be in the model, and changing them elsewhere doesn't change the `ETag`, since no update through this endpoint could lose them.

## Entity Use Cases
In the Application project can add use cases for the entity, e.g. `CreateInvoice`, `GetInvoice`, `ListInvoices`, `UpdateInvoice`, `DeleteInvoice` (with an Application model named `InvoiceModel`, so it doesn't clash with the domain entity `Invoice`) and any related api endpoints in the Api project. Make sure any such code added is covered under all applicable types of testing (e.g. Unit, Integration, Functional). After adding or changing endpoints, also update the frontend's [api types](src/web/README.md#api-types).

Also add an example of each endpoint to [Api.http](src/Api/Api.http), and check the [api's readme](src/Api/README.md) and the documents that it links to: what each permission allows ([Permissions](docs/users-and-permissions.md#permissions) and the parts below it), and the lists that [Filters of Lists](src/Api/README.md#filters-of-lists) and [Dates](src/Api/README.md#dates) name. A list that can be ordered by `ModifiedOn` also belongs in "Getting only what changed" in [OpenApiGeneralInformation](src/Api/Common/OpenApiGeneralInformation.cs), which is published.

The view of a list (`InvoiceView`) derives from the model that fits the base class of the entity (`SoftDeletableModel` for a `SoftDeletableEntity`, `ModifiableModel` for a `ModifiableEntity`, `CreatableModel` for a `CreatableEntity`, `BaseModel` for a `BaseEntity`), with a constructor that takes the entity (see [UserView](src/Application/Users/UserView.cs)). If a single item returns the same values as the list, use one model for both and no view, see [LabelModel](src/Application/Labels/LabelModel.cs). The list then returns `created`, `modified` and `deleted`, if the entity has them, in the same form as a single item.

Every list whose items have an id can also be sorted by it, and by when an item was created, modified and deleted, if the entity has those. A new list gets these orders like this:
- `InvoicesOrderingProperty` has the values that fit the base class of the entity: `Id`, `CreatedOn`, `ModifiedOn` and `DeletedOn` for a `SoftDeletableEntity`, only the first three for a `ModifiableEntity`, the first two for a `CreatableEntity`, and only `Id` for a `BaseEntity`. A value has the same name as its property. Start from [UsersOrderingProperty](src/Application/Users/UsersOrderingProperty.cs): the attribute above it gives the values their names in the api, and the first value is the default order (here `Number`).
- `InvoicesOrderer` derives from the class that fits it in the same way ([SoftDeletableOrderer](src/Application/Common/Infrastructure/SoftDeletableOrderer.cs), [ModifiableOrderer](src/Application/Common/Infrastructure/ModifiableOrderer.cs), [CreatableOrderer](src/Application/Common/Infrastructure/CreatableOrderer.cs) or [BaseOrderer](src/Application/Common/Infrastructure/BaseOrderer.cs)) and passes these values to it, so forgetting one doesn't compile. It only connects the other values itself. When nothing in the api or on the site can delete the items, use `ModifiableOrderer` for a `SoftDeletableEntity`, see [below](#without-deleted-items).
- `ListInvoicesRequestValidator` has the line `RuleFor(x => x.OrderingMethod).SetValidator(new OrderingMethodValidator()).OverridePropertyName(string.Empty);`. Without it more than three orders are a 500 instead of a 400.
- [CommonOrdererTests](test/Application.Tests.Unit/Common/Infrastructure/CommonOrdererTests.cs) checks by itself that the orderer has the class that goes with the filter, and that every value is connected, to the property with its name if there is one (so a misspelled name isn't noticed). `CommonOrderingTests` (see below) checks the order of the items that the api returns, and that the orders are validated.

```c#
internal sealed class InvoicesOrderer : SoftDeletableOrderer<InvoicesOrderingProperty, Invoice>
{
    public InvoicesOrderer() : base(id: InvoicesOrderingProperty.Id, createdOn: InvoicesOrderingProperty.CreatedOn, modifiedOn: InvoicesOrderingProperty.ModifiedOn, deletedOn: InvoicesOrderingProperty.DeletedOn)
    {
        Map(InvoicesOrderingProperty.Number, x => x.Number);
    }
}
```

Every list has a fixed order, because items can have the same date, and would otherwise be repeated or missing between pages:
- These classes add the id at the end, in the direction of the last order.
- When the items have no id, the orderer derives from [EnumQueryableOrderer](src/Application/Common/Infrastructure/EnumQueryableOrderer.cs) and states something else that is unique, e.g. `protected override IQueryableOrderer<T> Unique => By(x => x.Name);`. No list needs this now. A list that the caller can't sort has no orderer, and ends its own `OrderBy` with something unique. Hardly any test notices it when that isn't really unique.
- A page without any order is an error on both databases, but not in the unit tests, which use a database in memory.

Make a sub-object that can be without any values nullable, and keep it null then, so that it is left out of the answer. `SoftDeletableModel` does this for `deleted`, which is only there when the record is deleted. A list without items stays `[]`, because leaving it out can mean something else, e.g. that the caller may not see it.

A filter that searches (`...Contains`) uses [WhereContains](src/Application/Common/Extensions/TextSearchExtensions.cs), which ignores capitals on every database and can search in several properties: `result.WhereContains(filter.NumberContains, x => x.Number)`. Its `[Description]` says that capitals don't make a difference, and how long the text can be, see `NameContains` in [RolesFilter](src/Application/Roles/RolesFilter.cs). Compare an exact value with `==`, never with `ToLower()` (see [Entity Configuration](#entity-configuration---persistence-information)). `ListInvoicesRequestValidator` limits the length of the text to that of the property (`RuleFor(x => x.Filter.NumberContains).MaximumLength(Invoice.MaxLengthNumber).OverridePropertyName(nameof(InvoicesFilter.NumberContains));`), because SQL Server gives an error for a very long one. Add the filter to `List_TextToSearchTooLong_Status400KeyedByFilter` in [CommonFiltersTests](test/Api.Tests.Functional/CommonFiltersTests.cs).

To put the best matches of such a filter first, e.g. for suggestions while typing, add a value like `NumberMatch` to the orders and connect it to `TextSearchExtensions.GetMatchGroup`, see `NameMatch` in [RolesOrderer](src/Application/Roles/RolesOrderer.cs). This order does use `ToLower()`, also for the group of names that are exactly the text: it only sorts what the filter already found, so there is no index that it could use.

Every list whose items have an id has the same common filters: by id, and by when and by whom an item was created, modified and deleted, if the entity has those. The ones by id and by type key can have more than one value (`?Id=...&Id=...`). The lists of locales and time zones don't return an id, so they don't have them. A new list gets them like this:
- `InvoicesFilter` only has the filters of the invoice itself, and derives from the filter that fits the base class of the entity: [SoftDeletableFilter](src/Application/Common/Models/SoftDeletableFilter.cs) for a `SoftDeletableEntity`, [ModifiableFilter](src/Application/Common/Models/ModifiableFilter.cs) for a `ModifiableEntity`, [CreatableFilter](src/Application/Common/Models/CreatableFilter.cs) for a `CreatableEntity`, and [BaseFilter](src/Application/Common/Models/BaseFilter.cs) for a `BaseEntity`. A test fails if it is another one. The list of [entity types](src/Application/EntityTypes) is the example for a `BaseEntity`, which only has the filter and the order by id. When nothing in the api or on the site can delete the items, it is `ModifiableFilter` for a `SoftDeletableEntity`, see [below](#without-deleted-items).
- `ApplyFilter` starts with `var result = source.ApplyCommonFilters(filter);`. If it is generic, its `T` has to be known to be creatable, modifiable or soft deletable, like the entity (e.g. `where T : IReadOnlyInvoiceEntity`). Otherwise the filters for when and by whom silently do nothing.
- `ListInvoicesRequestValidator` has the line `RuleFor(x => x.Filter).SetValidator(new SoftDeletableFilterValidator()).OverridePropertyName(string.Empty);`, with the validator of the base class of the filter.
- The seeded data of the tests has at least two invoices, and all of them are created and modified by a user, label or process. If nothing else seeds them, add test data to `src/Infrastructure.Data.TestData`, like [TestUsers](src/Infrastructure.Data.TestData/Users/TestUsers.cs) and [TestUsersSeeder](src/Infrastructure.Data.TestData/Users/TestUsersSeeder.cs): register the seeder in `AddTestDataSeeding`, and call it in [ApplicationDatabaseTestDataSeeder](src/Infrastructure.Data.TestData/ApplicationDatabaseTestDataSeeder.cs). [CommonFiltersTests](test/Api.Tests.Functional/CommonFiltersTests.cs) then checks by itself that the new list has, applies and validates these filters, and fails when there is nothing to find. When the api can't add any and more test data would break the tests that count the records, let `AddItems` of `CommonOrderingTests` add the second one directly in the database, as the label there (`CommonFiltersTests` only needs one). Also add the address of the list to the ones it states, so that a filter that disappears is noticed. [CommonOrderingTests](test/Api.Tests.Functional/CommonOrderingTests.cs) finds the list too, and checks every order in both directions, for which it needs the second invoice. Add the address there as well.

The list of a `SoftDeletableEntity` also returns deleted items when they are requested with the option `Deleted` of `SoftDeletableFilter`. `ApplyCommonFilters` doesn't apply it, because it needs a permission. `ListInvoicesRequest` therefore has a required `CurrentUser`, which the controller fills in, and its handler starts with:

```c#
        var invoices = _dbContext.Invoices.WithDeleted(request.Filter.Deleted, request.CurrentUser, Permissions.Invoices.ReadDeleted, _logger, LogEventId);
        if (invoices.IsFailure) return invoices.Error; // the caller may not read deleted invoices

        var query = invoices.Value.ApplyFilter(filter: request.Filter) // ... as without deleted items
```

The endpoint for a single invoice has the same option, which a test verifies. Its action has the parameter `Deleted` with the same attributes as in [UsersController](src/Api/Controllers/V1/UsersController.cs), `GetInvoiceByIdRequest` has `CurrentUser` and `Deleted`, and its handler uses the same two lines, with `request.Deleted`, and with `request.Id` as the last argument, for the log.

- [WithDeleted](src/Application/Authorization/DeletedItemsQueries.cs) is the only way to find deleted items to return. It checks the permission, writes who asked for them to the log, and ignores the soft delete filter, so none of these can be forgotten.
- Other tables in that query still leave out their deleted records. A record that can't be deleted without the item, like the person of a user, needs its own `IgnoreSoftDeleteFilter()`, otherwise it is missing for a deleted item (see [GetUserByIdRequestHandler](src/Application/Users/Get/GetUserByIdRequestHandler.cs)). Don't use it for anything that can also be removed earlier, e.g. the lines of an invoice: the removed ones would show up again, also for an invoice that isn't deleted. `CommonFiltersTests` only notices this if it also adds and removes such a record of the newest invoice and checks that it is gone, so let it do that (like the contact details of a person there). To show the ones that were deleted together with the item, use `IgnoreSoftDeleteFilter()` in their own query and only take those with the same deleted date as the item, like the contact details in [GetPersonByIdRequestHandler](src/Application/People/Get/GetPersonByIdRequestHandler.cs).
- The tests of every list, [CommonFiltersTests](test/Api.Tests.Functional/CommonFiltersTests.cs) and [CommonOrderingTests](test/Api.Tests.Functional/CommonOrderingTests.cs), need at least one deleted invoice. `CommonOrderingTests` also needs an invoice that isn't deleted and was created after the other one was deleted, and fails without it, because an order by another date than `DeletedOn` wouldn't be noticed. Each has its own database, so put both invoices in the seeded data, or add them in `AddItems` of both tests (like the roles).

### Enums
An enum of Domain that the api returns or filters by needs `[JsonConverter(typeof(JsonStringEnumConverter<InvoiceStatus>))]`, so that the api uses the names of its values and not their numbers. Then never rename a value. Add it to the list of these enums in `CLAUDE.md` (Domain), and explain its values in one `/// <summary>` above the enum, see [ProcessStatus](src/Domain/Processes/ProcessStatus.cs).

A value in a body needs `IsInEnum` in the validator, because the api also accepts a number there, which can be one that doesn't exist. A value in an address doesn't need it: the framework already refuses such a number with a 400.

### Calculated Values
A value that is calculated from others, such as `EndedOn` of [ProcessModel](src/Application/Processes/ProcessModel.cs):
- Calculate it in the constructor of the model, which gets the entity, and not in the query: a date that is calculated in a query isn't marked as UTC.
- The database doesn't know it. To filter or sort by it, write the same rule once more as an expression, e.g. in `ApplyFilter` or in the orderer, and add an integration test that compares both for every combination of the values that it uses, see [ProcessRequestHandlerTests](test/Application.Tests.Integration/Processes/ProcessRequestHandlerTests.cs).
- An order with the name of a property of the entity has to sort by that property itself, otherwise `CommonOrdererTests` fails. So only add an order for a calculated value when the entity has no property with that name.

### Without Deleted Items
Nearly every entity is a `SoftDeletableEntity`, but the option `Deleted` is useless when nothing in the api or on the site can delete the items. Then leave it out:
- Use the class for a `ModifiableEntity` for the model, the filter, its validator and the orderer (`ModifiableModel`, `ModifiableFilter`, `ModifiableFilterValidator` and `ModifiableOrderer`), without `DeletedOn` in the orders.
- Leave out the permission `ReadDeleted`, `WithDeleted`, and the `CurrentUser` that is only needed for it. Deleted records are then never found.
- Add the entity to `_withoutDeletedItems` in [CommonFilterTests](test/Application.Tests.Unit/Common/Models/CommonFilterTests.cs), with the reason. Otherwise that test fails.
- "Getting only what changed" in [OpenApiGeneralInformation](src/Api/Common/OpenApiGeneralInformation.cs) also says for which lists you can't get deleted items, so name the list there too.

Add all of this as soon as something can delete the items. The examples are countries, which only the seeding deletes, and [labels](src/Application/Labels) and [processes](src/Application/Processes), which nothing deletes. The handler for a single label only has:

```c#
        var label = await _dbContext.Labels.GetEntityByIdAsync(id: request.Id, cancellationToken: cancellationToken);
        if (label == null)
        {
            _logger.LogDebug(LogEventId, "Label with id {LabelId} not found", request.Id);
            return LabelErrors.NotFound(request.Id);
        }
        return new LabelModel(label);
```

### Errors
A use case returns a `NotFoundError` or `ConflictError` with a message for people, and with what a program needs to tell the errors apart (see [RoleErrors](src/Application/Roles/RoleErrors.cs)):
- Add the entity to [NotFoundItem](src/Application/Common/NotFoundItem.cs), and each new reason for a 409 to [ConflictReason](src/Application/Common/ConflictReason.cs), e.g. `InvoiceNumberExists`. Use `ChangedConcurrently` for a request that can simply be repeated.
- Give each one a type in [ProblemTypes](src/Api/Common/ProblemTypes.cs), a row in the table of [OpenApiGeneralInformation](src/Api/Common/OpenApiGeneralInformation.cs), and a line with its value in the unit test [ProblemTypesTests](test/Api.Tests.Unit/Common/ProblemTypesTests.cs). That test and `OpenApiGeneralInformationTests` fail when one is missing.

## OpenAPI Texts
The OpenAPI document has to be enough for a developer of another system, who doesn't know this code. So every endpoint, parameter and controller needs a text, and every text in a request body an example (not the texts in a list, such as the names of columns). `Document_Development_EverythingHasText` in [OpenApiTests](test/Api.Tests.Functional/OpenApiTests.cs) fails when one is missing, but can't check whether a text is true. Use [RolesController](src/Api/Controllers/V1/RolesController.cs) as a guide.

| What                                             | Where                                                                                     |
|--------------------------------------------------|-------------------------------------------------------------------------------------------|
| Tag                                              | `[Description]` on the controller, because its `///` doesn't arrive                       |
| Endpoint                                         | `<summary>` and `<remarks>` on the action                                                 |
| Parameter of an action, e.g. `id`                | `<param>` on the action, or `[Description]` if the parameter has it already                |
| Parameter of a request (filters, pages, order)   | `[Description]` on the property, because the `///` of an inherited one doesn't arrive     |
| 404 and 409, each reason that there can be       | `<response>` on the action, which only works for a status code that the action declares. With more than one reason, say that `type` tells which one it is |
| Model or its property, if there is something to explain | `<summary>`, and for a text in a request body also `<example>`                     |
| Enum                                             | one `<summary>` on the type that explains the values, because `///` on a value doesn't arrive |

- **A `///` is for people who call the api and gets published, a `//` is for developers of the api.** So a `///` says nothing about how it works inside: no names of classes, files or scripts, and no reasons that have to do with security.
- Use simple English and short sentences, and speak to the reader ("you"). A summary is a few words, starts with a verb and has no period (`Create a role`). All other texts are sentences with a period.
- Say what the reader can't see: what happens, what isn't possible, and what to do then. Don't repeat a length or pattern of a body, because the document already has these, but do explain a pattern that is hard to read. The limits of a parameter aren't in the document, so say those.
- Check each text against the handler and the validator, also for a caller who isn't an administrator, and for a request that changes nothing. Look twice at words such as every, always, never and only.
- Put names of parameters, properties and values in code: `<c>` in a `///`, and backticks in a `[Description]`.
- Never use `<param>` for a header: its text ends up at the request body. `If-Match` and `Prefer` get their texts automatically, and so do the permission of the endpoint and the other errors.
- Don't write a `&` in a `///`: it has to be `&amp;` there, and is published like that. Write `OrderBy=StartedOn` with `Asc=false` instead.
- For a list, say what the default order is and what the maximum `Count` is.

## Frontend
The pages of the entity, in the order that works best. Shared components do most of the work, so each file is short, except the form. What they do exactly is described in the [frontend's readme](src/web/README.md). The new files go in a folder of their own in `src/web/src`, named as the address of the pages (`invoices`), with each test next to the file that it tests. A part that isn't about an entity goes in `shared`, see [Folders](src/web/README.md#folders).

### Api Types
[Generate the api types and rules](src/web/README.md#api-types), and give the types the pages use a name in [api.ts](src/web/src/api.ts):

```ts
export type Invoice = components['schemas']['Invoice']
export type InvoiceList = components['schemas']['ListInvoicesResult']
export type InvoiceOrderingProperty = components['schemas']['InvoicesOrderingProperty']
```

### List
A list is its columns, its filters and a [ListPage](src/web/src/shared/lists/ListPage.tsx), which does the rest: loading, errors, sorting, pages, the filter button, what an empty list says, keeping the filters, order, page size and page in the address, and remembering the columns and the page size that the user chose for this list. Examples: [Countries.tsx](src/web/src/countries/Countries.tsx) (the simplest), [Labels.tsx](src/web/src/labels/Labels.tsx) (only to look at, with links), [Users.tsx](src/web/src/users/Users.tsx) (sorted by several columns) and [People.tsx](src/web/src/people/People.tsx) (with links and "Add").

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
- The list starts with the first column that can be sorted, ascending. State a `defaultOrder` for another start, e.g. the newest first: `defaultOrder={{ ascending: false, property: 'StartedOn' }}`, see [Processes.tsx](src/web/src/processes/Processes.tsx). The api keeps its own default order, because the site always sends the order.
- `path` is the endpoint of the list, which has to be divided into pages, and has to allow 100 items at once (`MaximumAllowedCount` in its handler, also the default): the user can choose up to 100 per page. Columns and filters that it doesn't have don't compile. For the filters of the api see e.g. [Iso3166CountriesFilter.cs](src/Application/Iso3166Countries/Iso3166CountriesFilter.cs).
- Add a filter for what people look for in this list, not for everything the api can filter by: some filters, such as the id, are only useful for integrations. Start with the one that is used most, because the filter panel opens with it. Without `filters` there is no filter button, except for a user with `canReadDeleted`. Don't build a search box or another control to filter with.
- End with the shared filters of the dates that the list shows, `createdFilters` and `modifiedFilters` ([filters.ts](src/web/src/shared/lists/filters.ts)). Leave them out when they don't help anyone, e.g. for countries, which nearly all have the same dates.
- State `canReadDeleted` when the api of the list can return deleted items (the option `Deleted`), with the permission of this entity type; leave it out when it can't. Either mistake doesn't compile, but the permission of another entity type does. It also doesn't compile when the api can't sort by `DeletedOn`, or doesn't return `deleted` with each item: add these to the api first, otherwise a deleted item would say that it isn't. `ListPage` then adds the filters for deleted items and the column "Deleted" for a user who may see them. Never add `deletedFilters` to `filters` yourself: everyone would then get them, also without the permission.
- The `kind` of a filter follows from the type of the parameter in the api: `text` for a string, `number` for an integer (0 or more), `yesNo` for a boolean and `choice` for a fixed set of values (an enum in the api). A `choice` also needs its `choices`, each a value of the api with its text, and `offText`, the text for "not filtered", e.g. `{ kind: 'choice', label: 'Status', property: 'Status', offText: 'Any', choices: [['Draft', 'Draft'], ['Sent', 'Sent']] }`. A date with a time is a `dateTime`, and its name has to end with `OnMin` or `OnMax` (e.g. `PaidOnMin`, with the label "Paid from"): `Min` sends the first moment of the chosen day or minute and `Max` the last one. For a parameter with ids whose name ends with `Id`, use an `item`: one item of another list, which the user finds by typing a part of its name, e.g. `{ kind: 'item', label: 'Customer', property: 'CustomerId', search: customerSearch }`. Its `search` is like [roleSearch.ts](src/web/src/roles/roleSearch.ts), and that list needs an order by the best match first (`NameMatch`). Only add the filter for a user who may also see that other list, as [Users.tsx](src/web/src/users/Users.tsx) does. There is no kind yet for a date without a time, although `dateTime` compiles for it when its name ends the same way (the api then refuses it). The label of a filter is also the start of its badge, e.g. "Number contains: 2026".
- Show when an item was created and when it was last modified, if the entity has these dates, with the shared columns `createdColumn` and `modifiedColumn` ([dateColumns.tsx](src/web/src/shared/lists/dateColumns.tsx)). Make them extra when they don't help most people, e.g. for countries, which nearly all have the same dates: `{ ...createdColumn, isExtra: true }`.
- Every list also has the shared extra columns: `createdByColumn` right after `createdColumn`, `modifiedByColumn` right after `modifiedColumn`, and `idColumn` last. An extra column (`isExtra`) is only shown for a user who chose it. Use it for your own columns that only a few people need, or that make the list too wide for the others.
- What the user chose is saved by the label of the column. So the labels of a list have to differ from each other and have at most 50 characters, and after changing one, that column is back to its default. The list is saved by its path of the api, so that has to be one part after the version, as `/v1/invoices`. The user can't hide the first column: it names the item, and links to it.
- `name` is used in sentences, such as "No invoices match your filters" and "No invoices yet".
- Link to the page of an item with `ListLink`, so that the page can return to the list as it was, and show every date with a time with `DateTime`, which uses the time zone and format of the user. Never put a date without a time in `new Date()` without formatting it in UTC: `new Date('1990-05-01')` is midnight in UTC, which shows April 30 in America. Show a phone number with `formatPhoneNumber` ([phoneNumbers.ts](src/web/src/shared/forms/phoneNumbers.ts)).

### Pages
Add an entry per page to [pages.tsx](src/web/src/app/pages.tsx), each once its component exists. Only the list has a `menuLabel`, and only the page of an item has an `entityType`: the `Key` of the entity type in [SystemEntityTypes.cs](src/Domain/EntityTypes/SystemEntityTypes.cs), with which other pages can link to it. The menu is alphabetical and follows the order of this list, so put the pages of the entity together, where its menu label belongs. `/invoices/new` has to be before `/invoices/:id`, because that one fits this address too. The add and edit pages also need the permission to read, since they return to a page that shows the entity.

```tsx
  { path: '/invoices', Component: Invoices, menuLabel: 'Invoices', permissions: ['invoices.read'] },
  { path: '/invoices/new', Component: AddInvoice, permissions: ['invoices.read', 'invoices.create'] },
  { path: '/invoices/:id', Component: InvoiceDetails, entityType: 'invc', permissions: ['invoices.read'] },
  { path: '/invoices/:id/edit', Component: EditInvoice, permissions: ['invoices.read', 'invoices.update'] },
```

### Page Of An Item
Shows the values, with a link to each form that the user may open. Without an `ETag` the item can't be changed, so there is no link then either. [PersonDetails.tsx](src/web/src/people/PersonDetails.tsx) is the example, also for a button to delete the item, which asks first with [useQuestion](src/web/src/shared/items/useQuestion.tsx). Other records that belong to the item are shown with a [Table](src/web/src/shared/lists/Table.tsx) that is named by its heading, as the contact details in [PersonView.tsx](src/web/src/people/PersonView.tsx). When the user adds and removes them one by one, do that on this page: mark the changes first, and save them with one request, as the permissions in [RoleDetails.tsx](src/web/src/roles/RoleDetails.tsx). Its parts ([useMarks](src/web/src/shared/items/useMarks.ts), [useSaveMarks](src/web/src/shared/items/useSaveMarks.ts), [ChangesBar](src/web/src/shared/items/ChangesBar.tsx)) also take care of a change by someone else in the meantime, and of leaving the page. Link to another item, e.g. the person that an invoice is for, with an [ItemLink](src/web/src/shared/items/ItemLink.tsx), which is only a link for a user who may see that page: `<ItemLink type="pers" id={invoice.personId}>{invoice.personName ?? 'View person'}</ItemLink>` (a person can be without a name, and a link needs a text).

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

Show when and by whom an item was created and last modified with [CreatedAndModified](src/web/src/shared/items/CreatedAndModified.tsx), as in the example, if the entity has these dates. End with [ItemId](src/web/src/shared/items/ItemId.tsx). Put a [CopyButton](src/web/src/shared/CopyButton.tsx) behind any other value that people often need elsewhere, such as an email address.

If the api can also return a deleted item (the option `Deleted`), the page needs three things for it, as in the example. Nothing notices when one is forgotten, so test them:
- [useItem](src/web/src/shared/items/useItem.ts) loads the item, and also a deleted one for a user with the permission to read deleted items of this entity type. It asks for that one separately, and only after a 404: the api logs every request for deleted items. `useItem` doesn't compile for an entity without this option, see below.
- A [DeletedNote](src/web/src/shared/items/DeletedNote.tsx) at the top says that the item is deleted.
- The links and buttons to change or delete the item are only there when it isn't deleted (`!invoice.deleted`): a deleted item also has an `ETag`, but the api refuses every change of it with a 404.

For an entity [without deleted items](#without-deleted-items), load the item with `useApi` instead, and leave out the `DeletedNote`, see [LabelDetails.tsx](src/web/src/labels/LabelDetails.tsx):

```tsx
  const { data: label, error, reload } = useApi(getUrl('/v1/labels/{id}', { path: { id } }))
```

When another item is always deleted together with this one, such as the user of a person, only link to it from a deleted item for a user who may also read deleted items of that type. Otherwise the link leads to "not found". See `canSeeUser` in [PersonDetails.tsx](src/web/src/people/PersonDetails.tsx).

### Form
One form component for adding and editing, e.g. `InvoiceForm` (in `invoices/InvoiceForm.tsx`). No shared component does this part for you: start from [PersonForm.tsx](src/web/src/people/PersonForm.tsx). It exports the type of the values it saves (`InvoiceValues` below, as `PersonValues`), and its properties are `name` (for screen readers), `onSave`, `onCancel`, and only when editing the `invoice` and `onReload`. It:
- uses a [TextField](src/web/src/shared/forms/TextField.tsx) per value, with its `rules` from [api-rules.ts](src/web/src/api-rules.ts) (`rules={CreateInvoice.number}`), a `patternText` when the value has a pattern (what the text has to look like, after the label, e.g. "can only have letters (a-z), digits, and . _ - between them"), and `check` for any other rule. The field then says what is wrong while typing (only what typing more can't solve) and after leaving it, with a message that names it, and the browser doesn't submit the form while a field has a problem. A pattern is for a complete text: the endings of [fieldProblems.ts](src/web/src/shared/forms/fieldProblems.ts) are added to a text that can still become right, so the pattern has to match it with nothing, `a` or `@a` behind it. A pattern that doesn't (e.g. one that ends with digits, or has a fixed part like `^INV-\d{4}$`) gives its message too soon while typing. Then give `rules` without the pattern (`{ ...CreateInvoice.number, pattern: undefined }`) and check the pattern in `check`, as `PhoneNumberField` does with `readPhoneNumber`, or add an ending in fieldProblems.ts. `check` runs only for a text that isn't empty and that the rules accept. It returns a `FieldProblem` with its own text, which names the field like all messages do, and `isFinal` when typing more can't solve it (then it is shown while typing); see `findDuplicate` in [ContactDetailsForm.tsx](src/web/src/people/ContactDetailsForm.tsx). The field removes spaces at the start and the end, and shows the api's error until what is sent for the field changes (spaces at the start or the end don't remove it), so the form only passes that error on. The form saves from `onSubmit` and has no `noValidate`, so the browser refuses a Save while a field has a problem, as `PersonForm` does. To choose from a fixed set use a [SelectField](src/web/src/shared/forms/SelectField.tsx) for a short list (it doesn't show an error, since every entry is valid), and a [ChoiceField](src/web/src/shared/forms/ChoiceField.tsx) to search in a long one. For a phone number use a [PhoneNumberField](src/web/src/shared/forms/PhoneNumberField.tsx), as in [ContactDetailsForm.tsx](src/web/src/people/ContactDetailsForm.tsx)
- gives each required value `required`, with a [RequiredNote](src/web/src/shared/forms/RequiredNote.tsx) above the first field, and sends it as text, never as `null`: for `null` the api doesn't report the errors of the other values
- disables Save and Cancel while saving, and leaves them disabled after it succeeded, so that a fast second click doesn't save twice
- after an error keeps what was typed and moves the focus to the first field with an error, else to Save
- shows any other error below the buttons, with an [ErrorMessage](src/web/src/shared/ErrorMessage.tsx), e.g. a 409 for a number that is taken. When the form refuses a Save itself, it hides the message of an earlier Save (`onInvalidCapture`, see `isRefused` in PersonForm.tsx). After a 412, when someone else changed the item, it offers "Reload" (`onReload`)

### Add Page
[useFormPage](src/web/src/shared/forms/useFormPage.ts) returns to the right page after saving or cancelling. Example: [AddPerson.tsx](src/web/src/people/AddPerson.tsx).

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

### Edit Page
[EditPage](src/web/src/shared/forms/EditPage.tsx) loads the item, shows the form, saves with the `ETag` and returns. It needs an api that returns the `ETag` and requires it in `If-Match` (see [Updates](#updates)). Example: [EditPerson.tsx](src/web/src/people/EditPerson.tsx).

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

### Buttons
A button, or a link with the class `button`, is outlined by default. Use `primary` only for the one main action of a page (Add, Save), and `danger` for deleting. Put buttons that belong together in a `<div className="actions">`. Colors only come from the variables at the top of [index.css](src/web/src/index.css).

Only show a button or link that changes something to a user with its permission, from the `user` that the page gets (`PageProps`). It then also disappears by itself while the system is read-only. A button that needs no permission has to check `useSystemMode() === 'Normal'` itself, as [Profile.tsx](src/web/src/profile/Profile.tsx) does. What is marked on the page itself but not saved yet stays when the system becomes read-only, and can still be undone, but nothing more can be marked: see [RolePermissions.tsx](src/web/src/roles/RolePermissions.tsx). State `isForm` in the `ErrorMessage` of a form with text. See [The mode of the system](src/web/README.md#the-mode-of-the-system).

A button is only an icon, without a word, when all three are true: nearly everyone knows the icon, it is right next to what it applies to, and a wrong click is easy to undo or the site asks first. The trash can that removes a row ([RemoveButton](src/web/src/shared/items/RemoveButton.tsx)) is the example: it has the class `icon`, and its text in `aria-label` for screen readers and in `title` for the tooltip. Others are [CopyButton](src/web/src/shared/CopyButton.tsx) and the cross that removes a filter ([FilterBadges](src/web/src/shared/lists/FilterBadges.tsx)), which have a style of their own. Save, Cancel, "Add phone number" and "Delete person" keep their words.

### Tests
- Next to each component, with the responses of the api stated by the test. Only test what the component adds (its columns, filters, requests and permissions, and everything the form does), since the existing tests already cover the shared components. `ListPage` is covered by those of Countries, People and Users, so keep them. A list with `canReadDeleted` needs a test of its permission: that a user who may only read deleted items of another entity type has no filters for them, and that the api isn't asked for them, also with these filters in the address. Examples: [Users.test.tsx](src/web/src/users/Users.test.tsx), [PersonDetails.test.tsx](src/web/src/people/PersonDetails.test.tsx), [PersonForm.test.tsx](src/web/src/people/PersonForm.test.tsx), [AddPerson.test.tsx](src/web/src/people/AddPerson.test.tsx) and [EditPerson.test.tsx](src/web/src/people/EditPerson.test.tsx).
- In [App.test.tsx](src/web/src/app/App.test.tsx) add the addresses to the test that shows which permissions are missing. Also test a link to the new page from another one (an `ItemLink`), if there is one, with the key that the api returns: [pages.test.ts](src/web/src/app/pages.test.ts) fails when the page of an item has no `entityType`, one that doesn't exist or one that another page has, but it can't notice the key of another entity type.
- In [App.systemMode.test.tsx](src/web/src/app/App.systemMode.test.tsx) add every new page without a form to `hidden`, with the links and buttons that have to disappear while the system is read-only. It fails when a page is missing.
- End-to-end: open each new page in [pages.spec.ts](src/web/e2e/pages.spec.ts) with `expectAccessible`, and at the width of a phone in [narrow.spec.ts](src/web/e2e/narrow.spec.ts) with `expectFits`. Their database is new and has no invoices, so add one first with the add page. In `narrow.spec.ts` give it the longest possible values without spaces, as for the person there, otherwise a page that is too wide isn't noticed. If the site can't add one, let the test replace the answer of the api by one with these values (`page.route`), as for the labels there. Also add the list to the test with every column.

Finally add the new folder and its files to [Folders](src/web/README.md#folders) in the frontend's readme.
