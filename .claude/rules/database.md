---
paths:
  - "src/Infrastructure*/**/*"
  - "src/Domain/EntityTypes/SystemEntityTypes.cs"
  - "src/Shared/Extensions/GuidExtensions.cs"
  - "test/Infrastructure*/**/*.cs"
  - "test/Testing.Integration/Db/**/*.cs"
  - "tools/migrations*.ps1"
  - "docs/migrations.md"
---

# Database (Infrastructure)

## Providers

- `Infrastructure` doesn't depend on a provider. `Infrastructure.Data.Providers` is the only place that binds `ApplicationDbContext` to one (`AddApplicationDbContext`, `UseApplicationDbProvider`). The Api, the provider libraries and the test hosts all go through it.
- It also adds the EF exception processor, for Sqlite a `lower()` that knows more than A to Z, and an error for a query of a page (`Skip` or `Take`) without an order.
- `Infrastructure.Data.Sqlite` and `.SqlServer` have their own migrations. The one for SQL Server also has the `IApplicationDatabaseInitializer`, which creates the database, its users and their permissions with plain SQL.
- For another provider follow `docs/architecture.md` (Adding a Database Provider). It also lists what gives no error when you forget it.
- `BeginExclusiveTransactionAsync` lets only one process seed at a time, and only one request change several roles or permissions of the same user or role. The requests for a single role or permission don't take this lock.

## Text

- Text counts capitals on every database: `TextCollation`, set for every `string` in `ConfigureConventions`, except columns with `CaseInsensitiveCollation`.
- Don't combine or compare those columns, or the ones with `CaseSensitiveCollation` (exact values: permissions and logins), with other text in a query (`docs/new-entity.md`, Entity Configuration).

## Ids

- SQL Server has its own generator that does the same as `SequentialGuidValueGenerator` of EF Core, other providers use `Guid.CreateVersion7()`. Most ids for SQL Server don't have the variant of RFC 9562, the same as with EF Core.
- Ids that are fixed in the code (e.g. `SystemEntityTypes`) and those of the test data are UUIDv8: the third and fourth group start with an 8 (`00000005-0000-8000-8000-000000000000`). `SeededIdsTests` checks this.

## Migrations

- When the model changes, add a migration with the same name to **every** provider, see the commands in `docs/migrations.md`.
- The previous version of the Api has to keep working with a migration: first only add, and remove in a later release.
- The DbUpdater only undoes migrations with the argument `--target-migration`, which deletes data and must never become a setting.
- `./tools/migrations-squash-all.ps1` recreates the `Initial` migration, only while migrations aren't in real use. Existing local databases must then be deleted.

## Updating and Seeding

- `ApplicationDatabaseUpdater` migrates, gives the api access to the database, and seeds. The DbUpdater and the test databases use it.
- It doesn't migrate or seed a database with migrations that this version doesn't know. Creating or repairing its users with the connection string of the administrator comes before that check.
- `ApplicationDatabaseSeeder` runs a seeder per table in two transactions: when it fails, only the entity types, the labels and the failed process stay. Never use `UseSeeding` of EF Core.
- `Infrastructure` has no test data, and the image of the Api doesn't contain it either. It is in `Infrastructure.Data.TestData` (`AddTestDataSeeding()`, used by the provider libraries and the tests) and is reached through the optional `IApplicationDatabaseTestDataSeeder`. Seeding fails if `Seeding:Test:Enabled` is true without one.

## Database Users (SQL Server)

Their passwords are in `Databases:Application:SqlServer:{Api,Initialization,Migrations}:Password`. Sqlite has no users or schemas.

| User | Can |
|---|---|
| Api | read and write the schema `app`, and only read `ref`, no DDL |
| Migrations | everything in the application database (`db_owner`), also its users and permissions |
| Initialization | an administrator of the server, only to create the database and the user of the migrations (and logins, when the database isn't contained) |

- The permissions of the Api are in `ApplicationDatabaseInitializer` (`_apiPermissions`) and are given after every migrate. Add a new schema or permission there. To take one away also add a `REVOKE`.
- A name or password only gets into a statement through `Name` or `Text` of that class, because these statements can't have parameters.
- The Api and the DbUpdater each have their own `ConnectionStrings:SqlServer`, and only the DbUpdater has `ConnectionStrings:SqlServerInitialization`. A connection string is used as it is; only when it has a user and no password, `GetSqlServerConnectionString` adds the password setting of that user.
- **No error or log may contain a password or a complete connection string**, only the name of the setting. When a connection string or argument isn't valid, don't show any part of it either, because that can be the password. The names of the server, the database and the users are allowed.
