# Architecture

How the parts of the solution work together: the projects, what happens to a request, and what to change for another database provider. The steps for new code are in [Adding a new entity](new-entity.md).

## Projects

The solution follows Clean Architecture: each layer only knows the ones below it, so the rules of the application don't depend on the web framework or the database provider.

| Project | Has | Refers to |
|---|---|---|
| [Api](../src/Api/README.md) | the endpoints, authentication and authorization | Application, Infrastructure, Infrastructure.Data.Providers, ServiceDefaults |
| [Infrastructure.Data.Providers](../src/Infrastructure.Data.Providers) | the one place that chooses the database provider | Infrastructure |
| [Infrastructure](../src/Infrastructure/README.md) | the `ApplicationDbContext`, the tables, seeding | Application, Domain, Shared |
| [Application](../src/Application/README.md) | the use cases, their validation and their models | Domain |
| [Domain](../src/Domain/README.md) | the entities, the permissions, and rules that are always true | Shared |
| [Shared](../src/Shared) | small helpers, e.g. for ids | nothing |

Around these:

| Project | Has | Refers to |
|---|---|---|
| [Infrastructure.Data.Sqlite](../src/Infrastructure.Data.Sqlite/README.md) and [Infrastructure.Data.SqlServer](../src/Infrastructure.Data.SqlServer/README.md) | the migrations for one provider, and for SQL Server also creating the database and its users | Infrastructure, Infrastructure.Data.Providers, Infrastructure.Data.TestData |
| [Infrastructure.Data.TestData](../src/Infrastructure.Data.TestData) | test data, which is not in the Api | Infrastructure |
| [Infrastructure.Tools.DbUpdater](../src/Infrastructure.Tools.DbUpdater/README.md) | the tool that creates, migrates and seeds the database | the provider projects |
| [Bff](../src/Bff/README.md) | signing in for the browser, and forwarding its requests to the Api | only ServiceDefaults |
| [web](../src/web/README.md) | the frontend, which only talks to the Bff | nothing |
| [ServiceDefaults](../src/ServiceDefaults/README.md) | telemetry, health checks and resilience for the Api and the Bff | nothing |
| [AppHost](../src/AppHost/README.md) | starts everything during development | Infrastructure, Infrastructure.Data.Providers |

The Api never migrates or seeds the database. The DbUpdater does that before the Api starts, with a database user that has more rights (see [Database Users](#database-users)).

Within a layer the code is divided by entity and then by use case, e.g. [Application/Users/Update](../src/Application/Users/Update). What several entities share is in a folder `Common`.

## A Request, Step by Step

For example, someone changes a username in the frontend, which sends `PUT /api/v1/users/{id}`:

1. **The Bff** finds the access token in the encrypted cookie, and forwards the request to the Api as `PUT /v1/users/{id}` with that token. Other clients call the Api directly.
2. **Authentication** checks the token: who issued it, for which application, and until when it is valid. See [Authentication](authentication.md).
3. **[SystemModeMiddleware](../src/Api/Common/SystemModeMiddleware.cs)** reads the mode of the system. While it is down, the answer is a 503. See [Maintenance](maintenance.md).
4. **[Authorization](../src/Api/Common/RegisteredUserAuthorization.cs)** looks up the user of the token with their permissions, and checks the one that the action needs. No valid token is a 401, and no permission a 403. The user and their permissions are read again for every request, so a change counts from the next request.
5. **[The controller](../src/Api/Controllers/V1/UsersController.cs)** makes an `UpdateUserRequest` from the address, the headers and the body, and gives it to the mediator (`_mediator.Send`). It has no rules of its own about users.
6. **[LoggingBehavior](../src/Application/Common/Behaviors/LoggingBehavior.cs) and [ValidationBehavior](../src/Application/Common/Behaviors/ValidationBehavior.cs)** run before every use case, in this order. When the request isn't valid, the handler never runs, and the answer is a 400.
7. **[The handler](../src/Application/Users/Update/UpdateUserRequestHandler.cs)** is the use case. It loads the user, checks the rules that depend on the data (e.g. whether the username is taken), and saves the change.
8. **While saving**, [AuditingInterceptor](../src/Infrastructure/Data/Interceptors/AuditingInterceptor.cs) fills in who changed the user and when, and [SystemModeInterceptor](../src/Infrastructure/Data/Interceptors/SystemModeInterceptor.cs) refuses the change when the system isn't in the normal mode anymore.
9. **The controller** turns the result into an answer, here a 200 with the user and its new `ETag`.

The mediator is [DispatchR](https://github.com/hasanxdev/DispatchR). It looks like MediatR, but a request states its complete response type, including the `Task`, and a behavior calls the next one with its property `NextPipeline`.

Queries don't track what they load, because most requests only read. A use case that changes something asks for it with `AsTracking()`.

A deleted item stays in the database, so every query says what to do with deleted ones, usually with `WhereNotDeleted()`. [SoftDeleteChoiceInterceptor](../src/Infrastructure/Data/Interceptors/SoftDeleteChoiceInterceptor.cs) refuses a query that doesn't, before it reaches the database. It is one class and one line in `ApplicationDbContext`, so it is easy to change or remove. See [Adding a New Entity](new-entity.md).

## Results Instead of Exceptions

A use case returns a [`Result<T>`](../src/Application/Common/Result.cs): the value, or an `Error`. So its signature says that it can fail. [ApiControllerBase](../src/Api/Controllers/V1/ApiControllerBase.cs) turns each kind of error into an answer:

| Error | Answer | Meaning |
|---|---|---|
| `ValidationError` | 400 | the request isn't valid, with the messages for each field |
| `PermissionRequiredError` | 403 | what the request asks for needs another permission |
| `UserNotActiveError` | 403 | the user was disabled or deleted, also while the request was busy |
| `NotFoundError` | 404 | something that the request names doesn't exist |
| `ConflictError` | 409 | a rule doesn't allow it now, e.g. the username is taken |
| `VersionMismatchError` | 412 | someone else changed the item first, see [Preventing Lost Updates](../src/Api/README.md#preventing-lost-updates) |
| any other `Error` | 400 | |

Every error is sent as [problem details](https://www.rfc-editor.org/rfc/rfc9457). A `ConflictError` also has a reason and a `NotFoundError` says what is missing. [ProblemTypes](../src/Api/Common/ProblemTypes.cs) gives each of these its own `type`, so a client never has to read the message to tell them apart.

A use case that returns nothing uses `Result<Success>`, which becomes a 204.

What isn't expected stays an exception. [GlobalExceptionHandler](../src/Api/Common/GlobalExceptionHandler.cs) logs it and answers with a 500, which only shows the message of the exception in development.

The refusal of step 8 is also an exception (`SystemModeException`), because it can happen in every use case that saves something. None of them has to catch it: the same handler turns it into a 403 (read-only) or a 503 (down).

## Who and When

Use cases don't fill in who created, changed or deleted an item. `AuditingInterceptor` does that for everything that is saved with `SaveChanges`:

- **Who** comes from [`ICurrentActor`](../src/Application/Common/Interfaces/ICurrentActor.cs). In the Api that is the user of the request. Everywhere else, and in a request without a user, it is a fixed record with the name "System".
- **When** comes from `TimeProvider`, always in UTC. Tests can replace it with a clock of their own.
- Values that the code sets itself are kept. Seeding uses this to record its own process as the one who did it.
- Removing an item that supports it only marks it as deleted.
- An item that can be edited gets a new version.

`ExecuteUpdate` and `ExecuteDelete` of EF Core skip all of this, and also the check of the mode of the system. A test has a list of every place that uses them ([UncheckedChangesTests](../test/Application.Tests.Unit/SystemStatuses/UncheckedChangesTests.cs)).

## Database Users

With SQL Server the Api, the migrations and creating the database each have their own user, and each one can do no more than it needs. The Api can't create or change tables, and can only read the reference data, such as the countries (the schema `ref`). The functional tests use the same limited user, so code that needs more rights fails there first. The users and their rights are in the [readme of the DbUpdater](../src/Infrastructure.Tools.DbUpdater/README.md#users). Sqlite has no users or schemas.

## Adding a Database Provider

This list comes from the code. Nobody has added a third provider yet, so expect to find more.

**These give an error when you forget them**, at the latest when a test uses the new provider:

1. The name of the provider in [DbProviders](../src/Infrastructure/Data/DbProviders.cs), which is also the value of the setting `DbProvider` and the name of its connection string.
2. A case in `UseApplicationDbProvider` ([ServiceCollectionExtensions](../src/Infrastructure.Data.Providers/ServiceCollectionExtensions.cs)), with the EF Core package of the provider and the package of [EntityFramework.Exceptions](https://github.com/Giorgi/EntityFramework.Exceptions) for it. Use cases need the second one to recognize that a value isn't unique.
3. In [DatabaseFacadeExtensions](../src/Infrastructure/Data/DatabaseFacadeExtensions.cs): `CaseInsensitiveCollation`, `LockUntilTransactionEndsHint` and `BeginExclusiveTransactionAsync`. The last two are locks. Without them two changes at the same moment could both be saved, or a change could be saved after the system became read-only.
4. The filter of the unique indexes, `NotDeletedIndexFilter` in [EntityTypeBuilderExtensions](../src/Infrastructure/Data/Configurations/Extensions/EntityTypeBuilderExtensions.cs). It is plain SQL with the name of the column between square brackets, which e.g. PostgreSQL doesn't accept.
5. A project `Infrastructure.Data.<Provider>` for the migrations, like the one for Sqlite, with the same `.editorconfig` in its folder `Migrations`.
6. A case in the DbUpdater, in [Program](../src/Infrastructure.Tools.DbUpdater/Program.cs) and for the connection string in [ConfigurationExtensions](../src/Infrastructure.Tools.DbUpdater/ConfigurationExtensions.cs), and the new project in its [Dockerfile](../src/Infrastructure.Tools.DbUpdater/Dockerfile).
7. A case in the [AppHost](../src/AppHost/AppHost.cs), which starts the database and passes the connection string to the DbUpdater and the Api.

**These give no error**, so check them yourself:

- `TextCollation` and `CaseSensitiveCollation` in `DatabaseFacadeExtensions`: when the default of the database ignores capitals, both need a value for it.
- `DateTimeUtc` in the same file, the default of the columns with the dates of creation and modification. An unknown provider gets the function of SQL Server.
- The `lower` of the database has to know more than A to Z, because the filters that search in a text use it. The one of Sqlite doesn't, so it is [replaced](../src/Infrastructure.Data.Sqlite/README.md#text-comparison).
- The ids are UUIDv7 for every provider except SQL Server ([GuidExtensions](../src/Shared/Extensions/GuidExtensions.cs)). Check that the database sorts these by time, otherwise adding many records gets slow.
- The tests: [Testing.Integration](../test/Testing.Integration/README.md) treats every provider that isn't Sqlite as SQL Server, so it needs a template for the new one.
- [migrations-squash-all.ps1](../tools/migrations-squash-all.ps1) and the commands in [Migrations](migrations.md) name each provider, and so do the SQL statements in [Maintenance](maintenance.md#when-nobody-can-switch-back).
