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
| [Frontend](new-entity-frontend.md)                                                     | If it gets pages                                                  | Skip [Form](new-entity-frontend.md#form), [Add Page](new-entity-frontend.md#add-page), [Edit Page](new-entity-frontend.md#edit-page) and [Buttons](new-entity-frontend.md#buttons) |

[Labels](../src/Application/Labels) are the example of an entity that is only to look at, with their [pages](../src/web/src/labels).

## Domain Project

### System Entity Type
In [SystemEntityTypes.cs](../src/Domain/EntityTypes/SystemEntityTypes.cs) add a system entity type following the uniqueness instructions and also add it to the `All()` method.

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
While the system is read-only (see [Maintenance](maintenance.md)) nothing of an entity can be saved, and it needs nothing for that. Almost no entity should be an exception: apart from the mode itself (`SystemStatus`), only what a user chose for themselves and nothing else depends on, such as `UserAppearance`. Implement `ISavedWhileReadOnly` for such an entity, and add it to the list in `SavedWhileReadOnlyTests`.

### Dates
A date with a time (`DateTime`, e.g. when something was paid) is always in UTC, in the database and in the api, also for integrations. The exception is a date in an address, such as a filter: it can have any offset, and the api converts it to UTC (see [Dates](../src/Api/README.md#dates)). For people, only the frontend converts a date, to the time zone of the user. It also converts a day and time that someone chooses, e.g. in a filter, to a moment in UTC (`toMoment` in [moments.ts](../src/web/src/shared/dates/moments.ts)). A date without a time (`DateOnly`, e.g. a date of birth) is never converted, not even in the frontend.

- End the name of both with `On`, e.g. `PaidOn`.
- Saving a `DateTime` that isn't marked as UTC fails, and so does comparing a column to one (see `SetUtcValueConverterForAllDateTimeProperties`). The current time comes from `TimeProvider.GetUtcNow().UtcDateTime`.
- Compare the column itself. Nothing checks `DateTime.Now` inside a query, or with Sqlite a value that is compared to a calculated date, such as `PaidOn.Date`.
- The columns have no time zone: everything in them is UTC, so there is nothing to store. Loading a column marks the date as UTC. A date that is calculated in the query, or read with `SqlQuery`, isn't marked, so the code has to do that itself.
- A date with a time in an address (a filter, or part of the route) works by itself: [UtcDateTimeModelBinder](../src/Api/Common/UtcDateTimeModelBinder.cs) converts it to UTC, and refuses any other notation and a date without an offset. The parameter has to be a `DateTime`, not a `DateTimeOffset`: that one silently takes the time zone of the server when there is no offset.
- No endpoint accepts a date with a time in a body yet. The first one that does has to convert the date to UTC, and refuse a date without an offset. Without that, `2026-12-09T15:05+01:00` becomes the local time of the server, and saving it fails.
- The exception is a future appointment that people agree on in local time, e.g. "9:00 in Amsterdam". Store it as the local date and time with the name of the time zone. In UTC alone it would move when the country changes its rules.

## Application Project

### IApplicationDbContext
In [IApplicationDbContext.cs](../src/Application/Common/Interfaces/IApplicationDbContext.cs) add an alphabetized named (plural) `DbSet<T>` property for the entity.

```c#
    // alphabetize this in the file
    DbSet<Invoice> Invoices { get; }
```

### Log Events
In [LogEvents.cs](../src/Application/Common/LogEvents.cs) in the section of the file with all of the entity regions append a new region for the entity specifying at least the entity's constant integer start value which would reference the start value of the directly prior entity.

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
In [TestApplicationDbContext.cs](../test/Application.Tests.Unit/TestApplicationDbContext.cs) add an alphabetized named (plural) `DbSet<T>` property for the entity.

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

**Every query says for each of these tables what to do with soft deleted rows, directly after the table** (`_dbContext.Invoices.WhereNotDeleted()`), also for a table in a join or a subquery:
- `WhereNotDeleted()` for nearly everything. In a left join it belongs on the joined table: in the `where` at the end it would also leave out the rows without a match.
- `WithDeleted(...)` for an item or list that can show deleted ones. It checks the permission (see [Entity Use Cases](#entity-use-cases)).
- `IncludingDeletedUnchecked()` for everything else that needs the deleted ones too, e.g. uniqueness checks and seeding, or a record that is always deleted together with an item that was found with `WithDeleted`. Never use it in a query that decides access, unless that refuses deleted records itself.

[DeletedItemsQueriesTests](../test/Application.Tests.Unit/Authorization/DeletedItemsQueriesTests.cs) has a list of every use of the last two, and fails until a new one is added to it with the reason why it is safe.

There is no global query filter, so a query without a choice would also find the deleted rows. [SoftDeleteChoiceInterceptor](../src/Infrastructure/Data/Interceptors/SoftDeleteChoiceInterceptor.cs) therefore refuses it when it runs, with a message that names the table. It can't tell whether a choice is the right one, so add a test with a deleted row. It also doesn't see the tables in the text of `FromSql` or `SqlQuery`, so leave out the deleted rows in that text. It also refuses `Find`, `Reload` and `GetDatabaseValues`, which have no place for a choice, and `Where(x => x.DeletedOn == null && ...)`: use `WhereNotDeleted().Where(...)`.

**A foreign key to such a table** makes [SoftDeleteRelationsTests](../test/Infrastructure.Tests.Unit/Data/Configurations/SoftDeleteRelationsTests.cs) fail, until you add there whether parent and child are always deleted together. If they aren't:
- A query that reads the parent through a navigation property has to compare the `DeletedOn` of the parent itself, because the check only sees the tables that a query names: `.Where(x => x.Customer!.DeletedOn == null)`.
- A query that reads only the children has to check the parent too.

How to read another table:
- For the parent of the items in a list, a navigation property (`x.Customer!.Name`) is the simplest.
- Where access is decided, write the joins, each with `WhereNotDeleted()`, also when both are always deleted together.
- A list of children (`x.Lines`) also contains the deleted ones, so leave those out in the query.

Removing such an entity (`DbSet.Remove`) soft deletes it on save, only `ExecuteDelete` really deletes. Foreign keys to it should use `DeleteBehavior.ClientNoAction`, otherwise the removal fails while related records are being tracked (see `UserRoleConfiguration`). A unique index also covers soft deleted rows, unless it has the filter `EntityTypeBuilderExtensions.NotDeletedIndexFilter` (see `RoleConfiguration`).

A name that has to be unique whatever its capitals, like a username, gets `.UseCollation(_databaseFacade.CaseInsensitiveCollation())` on its property (see `RoleConfiguration`). Its unique index and every `==` in a query then ignore capitals on every database, with Sqlite only those of A to Z. Say in the text of its filter that capitals don't make a difference. Two rules:
- Never use `ToLower()` to compare an exact value in a filter: that reads the whole index instead of looking the value up.
- Don't combine or compare such a name with other text in a query, e.g. `x.DisplayName ?? x.Username`, `x.DisplayName == x.Username`, joining both with `+`, or a `Union` or `Concat` of both. SQL Server refuses it ("Cannot resolve the collation conflict") and Sqlite doesn't, so only the tests with SQL Server notice. Select both and combine them in C#, or sort by one after the other.

All other text counts capitals, on every database: `ApplicationDbContext` sets the collation for every property of the type `string`, so there is nothing to configure, with two exceptions:
- A value that must match exactly, such as a permission or an id from another system, gets `.UseCollation(_databaseFacade.CaseSensitiveCollation())` (see `UserIdentityConfiguration`), because SQL Server treats a few different characters as equal otherwise (`ß` and `ss`). Don't combine or compare it with other text in a query either.
- An enum that is stored as text isn't a `string` property, so it needs `.UseCollation(_databaseFacade.TextCollation())` itself.

Use batches when a query with a list of texts (`names.Contains(x.Name)`) has more than about 2,000 values in total, other lists included. EF Core then sends the lists in another way, and SQL Server gives the same error as above, whatever the collation of the column.

### ApplicationDbContext
In [ApplicationDbContext.cs](../src/Infrastructure/Data/ApplicationDbContext.cs)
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
For records that come from a file in the repository, and that nobody edits. `IanaTimeZones` is the example, also for referring to another seeded table. `Iso3166Countries` is the one for json files.

- Entity: inherit from `SeedableSoftDeletableEntity`.
- Configuration ([example](../src/Infrastructure/Data/Configurations/IanaTimeZoneConfiguration.cs)): use `RefSchema`, where the database user of the api can only read, `ConfigureSeedableSoftDeletableEntity`, and a unique index on the value that identifies a record in the file.
- In a folder below [Data](../src/Infrastructure/Data/IanaTimeZones): the file as it was downloaded, the class that reads it, the seeder, and a readme with the source, the version and how to update it. Add the file to [Infrastructure.csproj](../src/Infrastructure/Infrastructure.csproj) as an `EmbeddedResource`.
- The seeder skips a table that already has records, unless the method is `Full`, as in the DbUpdater. Then it inserts new records, updates the changed ones, soft deletes the ones that are no longer in the file, and restores the ones that returned.
- Add a seed event to `LogEvents`, the options to [SeedApplicationDatabaseOptions.cs](../src/Infrastructure/Data/SeedApplicationDatabaseOptions.cs), and the seeder to [DependencyInjection.cs](../src/Infrastructure/DependencyInjection.cs) and to [ApplicationDatabaseSeeder.cs](../src/Infrastructure/Data/ApplicationDatabaseSeeder.cs), after the tables that it refers to. It runs in the transaction of the `ApplicationDatabaseSeeder`, so never start one in a seeder.
- Tests: the seeder, the file (its count, that the values are unique and fit, and that what they refer to exists), and add the table to `ApplicationDatabaseSeederTests`, `DependencyInjectionTests`, `MigrationAndSeedingTests` (for each provider) and `DbUpdaterTests`. Also add the seeder to the lists in [UncheckedChangesTests](../test/Application.Tests.Unit/SystemStatuses/UncheckedChangesTests.cs) (for `ExecuteUpdate`) and [DeletedItemsQueriesTests](../test/Application.Tests.Unit/Authorization/DeletedItemsQueriesTests.cs) (for `IncludingDeletedUnchecked`), which fail until then.

## Compile Solution
At this point, if everything was done correctly, the solution should hopefully compile.

## New Migration
If a non-development environment doesn't exist yet, can simply run [migrations-squash-all.ps1](../tools/migrations-squash-all.ps1). This will delete and re-create the `Initial` migration, so any existing local development databases need to be deleted afterward. However once migrations are actually in use, a new migration would be needed. Choose a mostly unique name for the migration, e.g. `InvoiceEntityAdded` and execute each of the following commands (for all supported providers) from a terminal in the top level solution directory. See [migrations.md](migrations.md) for more information.

```
dotnet ef migrations add InvoiceEntityAdded --no-build --context ApplicationDbContext --project ./src/Infrastructure.Data.Sqlite
dotnet ef migrations add InvoiceEntityAdded --no-build --context ApplicationDbContext --project ./src/Infrastructure.Data.SqlServer
```

This should make changes in the `Migrations` folder/namespace inside all of the projects referenced in the commands above.

## Execute Tests
Execute all tests to make sure there aren't any outstanding issues. Can also manually execute the DbUpdater application against a local database server to create the database and view the table for the entity that was created.

## Permissions
Every endpoint must state who can call it, so before adding any for the entity add its permissions to [Permissions.cs](../src/Domain/Authorization/Permissions.cs), including `Descriptions`, which says in a few words what each one allows, for the people who give it to others. Separate reading from making changes, and don't rename or reuse a value once it is in use since the values are stored in the database. Only the name of a permission to look at something starts with `read` after the dot (`invoices.read-deleted`), and such a permission never allows a change: while the system is read-only, the pages of the frontend only get these.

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

Administrators have new permissions automatically, other users need to be given them (directly or through a role). Also add each endpoint to [PermissionTests.cs](../test/Api.Tests.Functional/PermissionTests.cs), which verifies that it requires its permission. A list with the option `Deleted` gets two more lines there, for `?Deleted=include` with `ReadDeleted` and with `Read`, because both are needed. A single item gets one with `?Deleted=include` and `ReadDeleted`, with the id of a deleted item if the seeded data has one, otherwise of any item. Rules that depend on the record (e.g. only the user's own records) belong in the use case's handler.

## Updates
If the entity can be edited, implement `IVersioned` (a `Guid Version` property) so that nobody can unknowingly overwrite someone else's change. The version is configured as a concurrency token and set on save automatically. Use `User` as a guide: [UpdateUserRequestHandler](../src/Application/Users/Update/UpdateUserRequestHandler.cs) for the use case, and [UsersController](../src/Api/Controllers/V1/UsersController.cs) for returning the version in the `ETag` header and requiring it in the `If-Match` header. The version only covers the entity's own record, so don't return an `ETag` for a model that also contains other records that the update can change, unless the version covers those too. A model with child records may return an `ETag` only if every change to a child record also saves the parent, so the parent's version covers it: `Person` is the example (its email addresses and phone numbers are `IPersonDetail`s, which `AuditingInterceptor` refuses to save without a change to their person), and so is `Role` with its permissions (`IRoleDetail`). When child records also have endpoints of their own that need no `If-Match`, as the permissions of a role do, requests at the same moment would fail on the version of the parent, so let them try again: see [RolePermissionChanges](../src/Application/Roles/RolePermissionChanges.cs). The one exception is the access of a user, which has a calculated version instead of the one of the user ([UserAccessQueries](../src/Application/Users/Access/UserAccessQueries.cs)), because not everyone who sees a user may know when their access changes. Such a version isn't checked by the save, so don't use it for anything else without a reason like that. Values shown from other records that this endpoint can't change are no problem (the `displayName` of a user, which is the person's): they may be in the model, and changing them elsewhere doesn't change the `ETag`, since no update through this endpoint could lose them.

## Entity Use Cases
In the Application project can add use cases for the entity, e.g. `CreateInvoice`, `GetInvoice`, `ListInvoices`, `UpdateInvoice`, `DeleteInvoice` (with an Application model named `InvoiceModel`, so it doesn't clash with the domain entity `Invoice`) and any related api endpoints in the Api project. Make sure any such code added is covered under all applicable types of testing (e.g. Unit, Integration, Functional). After adding or changing endpoints, also update the frontend's [api types](../src/web/README.md#api-types).

Also add a `.http` file next to the controller, e.g. `Invoices.http`, with an example of each endpoint (see [Users.http](../src/Api/Controllers/V1/Users.http) and [Sending Requests](development.md#sending-requests)). Give each request a heading that says what it does, and that starts with e.g. `Expect 409:` when it fails on purpose. Sent from top to bottom, all others have to succeed, so the order is: read, create, update, the ones that fail on purpose, delete. Then check the [api's readme](../src/Api/README.md) and the documents that it links to: what each permission allows ([Permissions](users-and-permissions.md#permissions) and the parts below it), and the lists that [Filters of Lists](../src/Api/README.md#filters-of-lists) and [Dates](../src/Api/README.md#dates) name. A list that can be ordered by `ModifiedOn` also belongs in "Getting only what changed" in [OpenApiGeneralInformation](../src/Api/Common/OpenApiGeneralInformation.cs), which is published.

The view of a list (`InvoiceView`) derives from the model that fits the base class of the entity (`SoftDeletableModel` for a `SoftDeletableEntity`, `ModifiableModel` for a `ModifiableEntity`, `CreatableModel` for a `CreatableEntity`, `BaseModel` for a `BaseEntity`), with a constructor that takes the entity (see [UserView](../src/Application/Users/UserView.cs)). If a single item returns the same values as the list, use one model for both and no view, see [LabelModel](../src/Application/Labels/LabelModel.cs). The list then returns `created`, `modified` and `deleted`, if the entity has them, in the same form as a single item.

Every list whose items have an id can also be sorted by it, and by when an item was created, modified and deleted, if the entity has those. A new list gets these orders like this:
- `InvoicesOrderingProperty` has the values that fit the base class of the entity: `Id`, `CreatedOn`, `ModifiedOn` and `DeletedOn` for a `SoftDeletableEntity`, only the first three for a `ModifiableEntity`, the first two for a `CreatableEntity`, and only `Id` for a `BaseEntity`. A value has the same name as its property. Start from [UsersOrderingProperty](../src/Application/Users/UsersOrderingProperty.cs): the attribute above it gives the values their names in the api, and the first value is the default order (here `Number`).
- `InvoicesOrderer` derives from the class that fits it in the same way ([SoftDeletableOrderer](../src/Application/Common/Infrastructure/SoftDeletableOrderer.cs), [ModifiableOrderer](../src/Application/Common/Infrastructure/ModifiableOrderer.cs), [CreatableOrderer](../src/Application/Common/Infrastructure/CreatableOrderer.cs) or [BaseOrderer](../src/Application/Common/Infrastructure/BaseOrderer.cs)) and passes these values to it, so forgetting one doesn't compile. It only connects the other values itself. When nothing in the api or on the site can delete the items, use `ModifiableOrderer` for a `SoftDeletableEntity`, see [below](#without-deleted-items).
- `ListInvoicesRequestValidator` has the line `RuleFor(x => x.OrderingMethod).SetValidator(new OrderingMethodValidator()).OverridePropertyName(string.Empty);`. Without it more than three orders are a 500 instead of a 400.
- [CommonOrdererTests](../test/Application.Tests.Unit/Common/Infrastructure/CommonOrdererTests.cs) checks by itself that the orderer has the class that goes with the filter, and that every value is connected, to the property with its name if there is one (so a misspelled name isn't noticed). `CommonOrderingTests` (see below) checks the order of the items that the api returns, and that the orders are validated.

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
- When the items have no id, the orderer derives from [EnumQueryableOrderer](../src/Application/Common/Infrastructure/EnumQueryableOrderer.cs) and states something else that is unique, e.g. `protected override IQueryableOrderer<T> Unique => By(x => x.Name);`. No list needs this now. A list that the caller can't sort has no orderer, and ends its own `OrderBy` with something unique. Hardly any test notices it when that isn't really unique.
- A page without any order is an error on both databases, but not in the unit tests, which use a database in memory.

Make a sub-object that can be without any values nullable, and keep it null then, so that it is left out of the answer. `SoftDeletableModel` does this for `deleted`, which is only there when the record is deleted. A list without items stays `[]`, because leaving it out can mean something else, e.g. that the caller may not see it.

A filter that searches (`...Contains`) uses [WhereContains](../src/Application/Common/Extensions/TextSearchExtensions.cs), which ignores capitals on every database and can search in several properties: `result.WhereContains(filter.NumberContains, x => x.Number)`. Its `[Description]` says that capitals don't make a difference, and how long the text can be, see `NameContains` in [RolesFilter](../src/Application/Roles/RolesFilter.cs). Compare an exact value with `==`, never with `ToLower()` (see [Entity Configuration](#entity-configuration---persistence-information)). `ListInvoicesRequestValidator` limits the length of the text to that of the property (`RuleFor(x => x.Filter.NumberContains).MaximumLength(Invoice.MaxLengthNumber).OverridePropertyName(nameof(InvoicesFilter.NumberContains));`), because SQL Server gives an error for a very long one. Add the filter to `List_TextToSearchTooLong_Status400KeyedByFilter` in [CommonFiltersTests](../test/Api.Tests.Functional/CommonFiltersTests.cs).

To put the best matches of such a filter first, e.g. for suggestions while typing, add a value like `NumberMatch` to the orders and connect it to `TextSearchExtensions.GetMatchGroup`, see `NameMatch` in [RolesOrderer](../src/Application/Roles/RolesOrderer.cs). This order does use `ToLower()`, also for the group of names that are exactly the text: it only sorts what the filter already found, so there is no index that it could use.

Every list whose items have an id has the same common filters: by id, and by when and by whom an item was created, modified and deleted, if the entity has those. The ones by id and by type key can have more than one value (`?Id=...&Id=...`). The lists of locales and time zones don't return an id, so they don't have them. A new list gets them like this:
- `InvoicesFilter` only has the filters of the invoice itself, and derives from the filter that fits the base class of the entity: [SoftDeletableFilter](../src/Application/Common/Models/SoftDeletableFilter.cs) for a `SoftDeletableEntity`, [ModifiableFilter](../src/Application/Common/Models/ModifiableFilter.cs) for a `ModifiableEntity`, [CreatableFilter](../src/Application/Common/Models/CreatableFilter.cs) for a `CreatableEntity`, and [BaseFilter](../src/Application/Common/Models/BaseFilter.cs) for a `BaseEntity`. A test fails if it is another one. The list of [entity types](../src/Application/EntityTypes) is the example for a `BaseEntity`, which only has the filter and the order by id. When nothing in the api or on the site can delete the items, it is `ModifiableFilter` for a `SoftDeletableEntity`, see [below](#without-deleted-items).
- `ApplyFilter` starts with `var result = source.ApplyCommonFilters(filter);`. If it is generic, its `T` has to be known to be creatable, modifiable or soft deletable, like the entity (e.g. `where T : IReadOnlyInvoiceEntity`). Otherwise the filters for when and by whom silently do nothing.
- `ListInvoicesRequestValidator` has the line `RuleFor(x => x.Filter).SetValidator(new SoftDeletableFilterValidator()).OverridePropertyName(string.Empty);`, with the validator of the base class of the filter.
- The seeded data of the tests has at least two invoices, and all of them are created and modified by a user, label or process. If nothing else seeds them, add test data to `src/Infrastructure.Data.TestData`, like [TestUsers](../src/Infrastructure.Data.TestData/Users/TestUsers.cs) and [TestUsersSeeder](../src/Infrastructure.Data.TestData/Users/TestUsersSeeder.cs): register the seeder in `AddTestDataSeeding`, and call it in [ApplicationDatabaseTestDataSeeder](../src/Infrastructure.Data.TestData/ApplicationDatabaseTestDataSeeder.cs). [CommonFiltersTests](../test/Api.Tests.Functional/CommonFiltersTests.cs) then checks by itself that the new list has, applies and validates these filters, and fails when there is nothing to find. When the api can't add any and more test data would break the tests that count the records, let `AddItems` of `CommonOrderingTests` add the second one directly in the database, as the label there (`CommonFiltersTests` only needs one). Also add the address of the list to the ones it states, so that a filter that disappears is noticed. [CommonOrderingTests](../test/Api.Tests.Functional/CommonOrderingTests.cs) finds the list too, and checks every order in both directions, for which it needs the second invoice. Add the address there as well.

The list of a `SoftDeletableEntity` also returns deleted items when they are requested with the option `Deleted` of `SoftDeletableFilter`. `ApplyCommonFilters` doesn't apply it, because it needs a permission. `ListInvoicesRequest` therefore has a required `CurrentUser`, which the controller fills in, and its handler starts with:

```c#
        var invoices = _dbContext.Invoices.WithDeleted(request.Filter.Deleted, request.CurrentUser, Permissions.Invoices.ReadDeleted, _logger, LogEventId);
        if (invoices.IsFailure) return invoices.Error; // the caller may not read deleted invoices

        var query = invoices.Value.ApplyFilter(filter: request.Filter) // ... as without deleted items
```

The endpoint for a single invoice has the same option, which a test verifies. Its action has the parameter `Deleted` with the same attributes as in [UsersController](../src/Api/Controllers/V1/UsersController.cs), `GetInvoiceByIdRequest` has `CurrentUser` and `Deleted`, and its handler uses the same two lines, with `request.Deleted`, and with `request.Id` as the last argument, for the log.

- [WithDeleted](../src/Application/Authorization/DeletedItemsQueries.cs) is the only way to find deleted items to return. It checks the permission, writes who asked for them to the log, and leaves out what wasn't asked for, so none of these can be forgotten.
- Other tables in that query need their own choice. A record that can't be deleted without the item, like the person of a user, needs `IncludingDeletedUnchecked()`, otherwise it is missing for a deleted item (see [GetUserByIdRequestHandler](../src/Application/Users/Get/GetUserByIdRequestHandler.cs)). Don't use it for anything that can also be removed earlier, e.g. the lines of an invoice: the removed ones would show up again, also for an invoice that isn't deleted. `CommonFiltersTests` only notices this if it also adds and removes such a record of the newest invoice and checks that it is gone, so let it do that (like the contact details of a person there). To show the ones that the item had when it was deleted, don't delete them with the item, and read them in their own query, with `WhereNotDeleted()`, like the contact details in [GetPersonByIdRequestHandler](../src/Application/People/Get/GetPersonByIdRequestHandler.cs).
- The tests of every list, [CommonFiltersTests](../test/Api.Tests.Functional/CommonFiltersTests.cs) and [CommonOrderingTests](../test/Api.Tests.Functional/CommonOrderingTests.cs), need at least one deleted invoice. `CommonOrderingTests` also needs an invoice that isn't deleted and was created after the other one was deleted, and fails without it, because an order by another date than `DeletedOn` wouldn't be noticed. Each has its own database, so put both invoices in the seeded data, or add them in `AddItems` of both tests (like the roles).

### Enums
An enum of Domain that the api returns or filters by needs `[JsonConverter(typeof(JsonStringEnumConverter<InvoiceStatus>))]`, so that the api uses the names of its values and not their numbers. Then never rename a value. Explain its values in one `/// <summary>` above the enum, see [ProcessStatus](../src/Domain/Processes/ProcessStatus.cs).

A value in a body needs `IsInEnum` in the validator, because the api also accepts a number there, which can be one that doesn't exist. A value in an address doesn't need it: the framework already refuses such a number with a 400.

### Calculated Values
A value that is calculated from others, such as `EndedOn` of [ProcessModel](../src/Application/Processes/ProcessModel.cs):
- Calculate it in the constructor of the model, which gets the entity, and not in the query: a date that is calculated in a query isn't marked as UTC.
- The database doesn't know it. To filter or sort by it, write the same rule once more as an expression, e.g. in `ApplyFilter` or in the orderer, and add an integration test that compares both for every combination of the values that it uses, see [ProcessRequestHandlerTests](../test/Application.Tests.Integration/Processes/ProcessRequestHandlerTests.cs).
- An order with the name of a property of the entity has to sort by that property itself, otherwise `CommonOrdererTests` fails. So only add an order for a calculated value when the entity has no property with that name.

### Without Deleted Items
Nearly every entity is a `SoftDeletableEntity`, but the option `Deleted` is useless when nothing in the api or on the site can delete the items. Then leave it out:
- Use the class for a `ModifiableEntity` for the model, the filter, its validator and the orderer (`ModifiableModel`, `ModifiableFilter`, `ModifiableFilterValidator` and `ModifiableOrderer`), without `DeletedOn` in the orders.
- Leave out the permission `ReadDeleted`, `WithDeleted`, and the `CurrentUser` that is only needed for it, and start the queries with `WhereNotDeleted()`. Deleted records are then never found.
- Add the entity to `_withoutDeletedItems` in [CommonFilterTests](../test/Application.Tests.Unit/Common/Models/CommonFilterTests.cs), with the reason. Otherwise that test fails.
- "Getting only what changed" in [OpenApiGeneralInformation](../src/Api/Common/OpenApiGeneralInformation.cs) also says for which lists you can't get deleted items, so name the list there too.

Add all of this as soon as something can delete the items. The examples are countries, which only the seeding deletes, and [labels](../src/Application/Labels) and [processes](../src/Application/Processes), which nothing deletes. The handler for a single label only has:

```c#
        var label = await _dbContext.Labels.WhereNotDeleted().GetEntityByIdAsync(id: request.Id, cancellationToken: cancellationToken);
        if (label == null)
        {
            _logger.LogDebug(LogEventId, "Label with id {LabelId} not found", request.Id);
            return LabelErrors.NotFound(request.Id);
        }
        return new LabelModel(label);
```

### Errors
A use case returns a `NotFoundError` or `ConflictError` with a message for people, and with what a program needs to tell the errors apart (see [RoleErrors](../src/Application/Roles/RoleErrors.cs)):
- Add the entity to [NotFoundItem](../src/Application/Common/NotFoundItem.cs), and each new reason for a 409 to [ConflictReason](../src/Application/Common/ConflictReason.cs), e.g. `InvoiceNumberExists`. Use `ChangedConcurrently` for a request that can simply be repeated.
- Give each one a type in [ProblemTypes](../src/Api/Common/ProblemTypes.cs), a row in the table of [OpenApiGeneralInformation](../src/Api/Common/OpenApiGeneralInformation.cs), and a line with its value in the unit test [ProblemTypesTests](../test/Api.Tests.Unit/Common/ProblemTypesTests.cs). That test and `OpenApiGeneralInformationTests` fail when one is missing.

## OpenAPI Texts
The OpenAPI document has to be enough for a developer of another system, who doesn't know this code. So every endpoint, parameter and controller needs a text, and every text in a request body an example (not the texts in a list, such as the names of columns). `Document_Development_EverythingHasText` in [OpenApiTests](../test/Api.Tests.Functional/OpenApiTests.cs) fails when one is missing, but can't check whether a text is true. Use [RolesController](../src/Api/Controllers/V1/RolesController.cs) as a guide.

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
See [Adding The Pages Of A New Entity](new-entity-frontend.md).
