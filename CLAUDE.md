# CLAUDE.md

This file provides guidance to Claude Code (claude.ai/code) when working with code in this repository.

## What this is

Desic is a .NET solution **template** — a reference starting point for new APIs following DDD / Clean Architecture. The included entity types are deliberately minimal; the value is the boilerplate, infrastructure, and testing framework. Targets **.NET 10** (LTS; the SDK is pinned to 10.0.x in `global.json`). Solution file is `Desic.slnx` (the new XML-based format).

## Common commands

All commands run from the top-level solution directory (PowerShell); the `tools/*.ps1` scripts work from any directory.

```powershell
# Build
dotnet build Desic.slnx

# Test (Microsoft.Testing.Platform runner, configured in global.json)
dotnet test
dotnet test --ignore-exit-code 8 -- --filter-trait "Type=Unit"          # Unit only
dotnet test --ignore-exit-code 8 -- --filter-trait "Type=Integration"    # Integration only
dotnet test --ignore-exit-code 8 -- --filter-trait "Type=Functional"     # Functional only
# --ignore-exit-code 8 prevents failures when a project has 0 matching tests for the filter

# Tests with coverage report (writes coverage-report/index.html)
./tools/dotnet-test-with-coverage-report.ps1

# Code format verification (CI runs this; it fails the build on non-compliant code)
./tools/dotnet-format-verification.ps1   # = dotnet format Desic.slnx --verify-no-changes

# Frontend (src/web)
npm run dev      # vite dev server
npm run build    # tsc -b && vite build
npm run lint     # eslint (type-aware), and checks that src/api-types.ts and src/api-rules.ts are up to date
npm run generate # src/api-types.ts and src/api-rules.ts from openapi.json, after changing the api
npm test         # vitest, all tests once
npm run test:e2e # playwright, starts the complete application (needs Docker, and the AppHost must not be running)
```

Running a single test: use `--filter` with the test runner, e.g.
`dotnet test --project test/Application.Tests.Unit --filter "FullyQualifiedName~CreateUser"`. Under Microsoft.Testing.Platform `dotnet test` takes no positional project path: the path goes to the test hosts and zero tests run.

## Running the application

**Preferred:** launch the **AppHost** project (Aspire) with the `https` profile. AppHost orchestrates the full dependency graph in order: database resource → `db-updater` (runs to completion) → `api` → `bff` (which also waits for `web`, the Vite dev server, and Keycloak). Open the application with the address of the `bff`. It generates the passwords it needs (`AddGeneratedSecret`, stored by Aspire outside of the repository) and passes them to the projects as environment variables. Tests and projects started without Aspire read the database passwords from user secrets instead (`tools/create-user-secrets.ps1`).

Individual projects (`Api`, `Infrastructure.Tools.DbUpdater`) can be launched directly, but only if their dependencies (a running DB server, an initialized/migrated/seeded application database) are already available.

The active database is chosen at runtime by the `DbProvider` configuration value: `Sqlite` or `SqlServer` (default in the Api). AppHost provisions the matching resource and passes the connection string down to `db-updater` (via `--ConnectionStrings:*` args) and `api` (via `ConnectionStrings__*` env vars).

## Architecture

Clean Architecture with strict layer dependencies (Domain ← Application ← Infrastructure ← Api). Each layer's services are registered through an `AddDomain()` / `AddApplication()` / `AddInfrastructure()` extension (`DependencyInjection.cs` per project), wired together in `Api/Program.cs`.

Projects under `src/`:
- **Domain** — entities and domain rules. Entities derive from `BaseEntity` → `CreatableEntity` → `ModifiableEntity` → `SoftDeletableEntity`. `SystemEntityTypes.cs` is the central registry of entity types. `ValueSource` carries a `JsonConverter` attribute, the only serialization attribute in Domain. A `User` links to a `Person` (names and contact details), which can exist without a user.
- **Application** — use cases, organized by **vertical slice** (e.g. `Users/Create/`, `Iso3166Countries/List/`). Each slice typically has a `*Request`, `*RequestHandler`, `*Result`, `*RequestValidator` (plus a model `*Validator` where there is a model), and a model class. Requests (and what they carry: pagination, filters, ordering, input models) are immutable `sealed record`s with `init` properties and no request base classes; list handlers use the sanitized copy returned by `Pagination.Sanitize` rather than changing the request. Every list has a fixed order, otherwise items can be repeated or missing between pages: `BaseOrderer` (`Common/Infrastructure/`) adds the id as the last order, and an orderer of items without an id states something else that is unique (`Unique`); a list that the caller can't order ends its own `OrderBy` with something unique. Application models are suffixed `Model` (e.g. `UserModel`) so they don't clash with the Domain entities (`User`); the Api strips the suffix from OpenAPI schema names (`OpenApiSchemaReferenceIds`). Defines `IApplicationDbContext` and the pagination/ordering/filtering infrastructure in `Common/`. Filters that search (`...Contains`) use `WhereContains` (`Common/Extensions/TextSearchExtensions.cs`), which ignores capitals on every database; compare exact values with `==`, never with `ToLower()`. The filter of a list whose items have an id derives from the one that fits the base class of its entity (`BaseFilter`: `Id`; `CreatableFilter` and `ModifiableFilter`: also when and by whom; `SoftDeletableFilter`: also when and by whom deleted, and the option `Deleted`, which `WithDeleted` applies, see Authorization), its `ApplyFilter` starts with `ApplyCommonFilters`, and its request validator uses the validator with the same name, e.g. `SoftDeletableFilterValidator` (`new-entity.md`, Entity Use Cases). Its orderer derives in the same way from `BaseOrderer`, `CreatableOrderer`, `ModifiableOrderer` or `SoftDeletableOrderer`, and passes them the values of its own enum for `Id`, `CreatedOn`, `ModifiedOn` and `DeletedOn`.
- **Infrastructure** — `ApplicationDbContext`, EF Core entity configurations (`Data/Configurations/`), seeding (`ApplicationDatabaseSeeder` running per-table seeders, invoked by EF Core `UseSeeding`/`UseAsyncSeeding`). Provider-agnostic. Text counts capitals on every database (`TextCollation`, set for every `string` in `ConfigureConventions`), except columns with `CaseInsensitiveCollation`; don't combine or compare those, or the ones with `CaseSensitiveCollation` (exact values: permissions and logins), with other text in a query (`new-entity.md`, Entity Configuration). Holds no test data: test data seeding is reached through the optional `IApplicationDatabaseTestDataSeeder` hook (seeding fails if `Seeding:Test:Enabled` is true but no hook is registered).
- **Infrastructure.Data.Providers / .Sqlite / .SqlServer** — provider-specific concerns. `Infrastructure.Data.Providers` is the single place that binds `ApplicationDbContext` to a provider (`AddApplicationDbContext` / `UseApplicationDbProvider`: `UseSqlite`/`UseSqlServer` + the EF exception processor, for Sqlite a `lower()` that knows more than A to Z, and an error for a query of a page (`Skip` or `Take`) without an order); the Api, the provider libraries and the test hosts all go through it. Each provider library holds its own EF Core migrations (and, for SqlServer, database initialization: `ApplicationDatabaseInitializer`). To add a new database provider, add a case to that switch and to `CaseInsensitiveCollation` (an unknown provider is an error). If its default ignores capitals, also add one to `TextCollation` and `CaseSensitiveCollation`; nothing gives an error when you forget that. Check that its `LOWER` knows more than A to Z, for `WhereContains`. Create a parallel `Infrastructure.Data.<Provider>` library for its migrations.
- **Infrastructure.Data.TestData** — test data kept out of the production assemblies (the Api image does not contain it): generators (`TestUsers`, `ToTestData`) and their seeders (`TestUsersSeeder`, behind `ApplicationDatabaseTestDataSeeder`), registered by `AddTestDataSeeding()`. Referenced by the provider libraries (which register it, so the DbUpdater, design-time factories and test databases can seed it when enabled) and by the tests.
- **Shared** — cross-cutting helpers, e.g. `GuidExtensions` (sequential GUID generation).
- **Api** — ASP.NET Core controllers (`Controllers/V1/`), DTOs, health checks, startup background service. Controllers are thin: they build a request and call `_mediator.Send(...)`. Paths are lowercase kebab-case (`/v1/entity-types`): `[controller]` is converted by `KebabCaseParameterTransformer`, write literal route segments that way yourself. `LowercaseUrls` also lowercases route values in generated urls, so don't generate links with case-sensitive values.
- **Bff** — backend-for-frontend, the only address the browser uses (`src/Bff/README.md`): signs in with OpenID Connect, keeps the tokens in an encrypted `SameSite=Strict` cookie (`AccessTokenRenewal` renews them), and forwards `/api/*` to the Api with the access token and everything else to the Vite dev server (YARP). When deployed (no `Frontend:Address`) it serves the built frontend from `wwwroot` instead; the workflow (`bff` artifact) and `src/Bff/Dockerfile` put it there. Requests that can change something need `Sec-Fetch-Site: same-origin`. `SecurityHeaders` adds a Content-Security-Policy that blocks inline scripts and everything from other addresses, and `Cache-Control: no-store` to `/api` responses without a `Cache-Control` of their own. It has no business logic and no references to the other layers.
- **ServiceDefaults** — shared Aspire service configuration (telemetry, health, resilience).
- **AppHost** — Aspire orchestration host (see "Running the application").
- **Infrastructure.Tools.DbUpdater** — standalone console app that initializes, migrates, and seeds the application database. Used both at startup (via AppHost) and as a deployable migration tool.
- **web** — minimal React 19 + TypeScript + Vite frontend (`src/web/README.md`): sign in, register, your own details, countries, users and people, each page at its own address (React Router; the pages, with their menu entry and permissions, are listed in `src/app/pages.tsx`: add a page there). Every entity with pages has a folder in `src`, named as their address (`people`), with each test next to the file that it tests; parts that aren't about an entity are in `shared` (`lists`, `items`, `forms`, `dates`), which never imports an entity or `app` (except in tests), and what is around the pages is in `app` (`src/web/README.md`, Folders). The page of an item (`/people/:id`) also states the key of its entity type there (`entityType`), and shows when and by whom the item was created and modified with `CreatedAndModified`, if it has these dates. The page of an item that can be deleted loads it with `useItem` (which also finds a deleted one, for a user with the permission), shows a `DeletedNote`, and offers nothing to change a deleted one. Link to an item with `ItemLink`, except from its own list (`ListLink`). Build pages from the shared parts: `ListPage` for a list, `EditPage` for changing an item, and `useFormPage` for any other page with a form; `new-entity.md` (Frontend) has an example of each. A list states its filters as data (`filters`), ending with the shared ones of the dates that it shows (`...createdFilters, ...modifiedFilters`), which are all behind one filter button, and shows these dates with the shared columns (`createdColumn`, `modifiedColumn`). A list whose api can return deleted items states `canReadDeleted` (whether the user has the permission); `ListPage` then adds the filters and the column for them, so never add those to the list. Never build a search box or another control to filter with. Buttons are outlined unless they have the class `primary`, which is only for the one main action of a page (`danger` for deleting). A button is only an icon when nearly everyone knows it, it is right next to what it applies to, and a wrong click is easy to undo or the site asks first (the trash can of a contact row, with its text in `aria-label` and `title`); all other buttons have a word. Mark a required field with `required` on its `TextField`, give every text field that can be changed its `rules` from `src/api-rules.ts` (and a `patternText` when it has a pattern; read-only fields need none, and `PhoneNumberField` checks a phone number), and put a `RequiredNote` above the first field of the form. To choose from a list use `SelectField` when it is short and `ChoiceField` when it is long. Enter a phone number with `PhoneNumberField` and show it with `formatPhoneNumber`; in the api it is always complete (`+442079460958`). Calls the Api only through `src/api.ts` (`/api/...` on the BFF); login is a link and logout a form, not `fetch`. Its types come from `src/api-types.ts`, and the lengths and patterns of its texts from `src/api-rules.ts`, both generated from `openapi.json`: after changing the Api's endpoints or models, run `OpenApiTests` (functional; fails once and updates `openapi.json`), then `npm run generate`. `.npmrc` blocks install scripts, packages from git and versions released less than 7 days ago; don't work around it without asking.

### Mediator (DispatchR)

This project uses **DispatchR**, not MediatR (MediatR was removed; do not reintroduce it). It is only for Application use cases (registered once, by `AddApplication`); infrastructure plumbing such as seeding, csv resource reading and database initialization uses plain injected services instead. The signatures differ:
- Requests implement `IRequest<TRequest, TResponse>` where `TResponse` is the **full** return type, e.g. `IRequest<CreateUserRequest, Task<Result<CreateUserResult>>>`.
- Handlers implement `IRequestHandler<TRequest, Task<Result<...>>>` with `Handle(TRequest request, CancellationToken ct)`.
- Pipeline behaviors (`Application/Common/Behaviors/`: `LoggingBehavior`, `ValidationBehavior`) implement `IPipelineBehavior<TRequest, Task<TResponse>>` and chain via a `NextPipeline` property (not a `next` delegate). Order is set in `Application/DependencyInjection.cs` via `options.PipelineOrder`.

### Result pattern

Use cases return `Result<T>` rather than throwing for expected failures. Validation/business failures return an `Error`; success returns the value. Controllers resolve it with `ToActionResult(result)` (`ApiControllerBase`: success → 200, failure → the matching problem response); `Create` builds its 201 itself. Use cases with nothing to return use `Result<Success>`, resolved with `ToNoContentResult(result)` (204). Responses common to every action (401/403) are declared once on `ApiControllerBase`. In the OpenAPI document `OpenApiProblemResponses` describes every 4xx as `application/problem+json` and adds the ones returned by the framework itself (400 for non-string path/query parameters or a body, 413 for a body over the size limit, 415 for a body; `ApiControllerBase` limits bodies to 100 KB unless an action sets its own limit), so actions only declare the errors they return; `OpenApiCreatedResponses` adds the `Location` and `Entity-Id` headers to every 201, so each one must send both; `OpenApiRequiredResponseProperties` marks the non-nullable properties of successful responses as required (null values are omitted from responses); `OpenApiValidationRules` adds the length and pattern rules of the FluentValidation model validators (so patterns must also be valid in JavaScript); `OpenApiUtcDates` describes every date with a time as UTC, except in an address, where it can have any offset; `OpenApiOperationIds` sets the operation ids (`Users_Get`), so renaming a controller or action renames the method in generated clients, and overloaded actions need an explicit route name; responses are listed by status code (`OpenApiResponseOrdering`).

Validation uses **FluentValidation** only (no DataAnnotations on request models, except for the `[Range]` of the `Pagination` query parameters) and runs in the mediator pipeline: `ValidationBehavior` (`Application/Common/Behaviors/`, ordered after `LoggingBehavior`) runs every `IValidator<TRequest>` before the handler and returns a `ValidationError` for `Result<T>` responses, so handlers don't validate. Give each request that needs it a `*RequestValidator : AbstractValidator<*Request>`; reuse a model validator via `RuleFor(x => x.Model).SetValidator(new ...Validator()).OverridePropertyName(string.Empty)` so error keys match the request body (`Username`, not `Model.Username`). Pipeline behaviors must stay fully generic over `TResponse` (`IPipelineBehavior<TRequest, Task<TResponse>>`): DispatchR closes every behavior it finds for every request, and one constrained to `Task<Result<T>>` makes `AddDispatchR` throw. Requests with a non-generic `Task` response get no pipeline behaviors.

### Authentication

The Api only validates JWT access tokens issued by an external identity provider (plain `JwtBearer`, no vendor SDK; `Api/Common/AuthenticationExtensions.cs`). Settings are bound by the framework from `Authentication:Schemes:Bearer` (`Authority` + `ValidAudience`); startup fails without an audience and an authority/issuer. The fallback and default authorization policies require a valid token of a registered, active user everywhere (`RegisteredUserAuthorization.cs`), so even an endpoint without any attribute is protected (but see Authorization: each one must state who can call it); named policies replace these, so they must include `RegisteredUserRequirement`. Use `AllowAnonymous` to opt out (currently all health checks and the development OpenAPI document). There is deliberately no switch to disable authentication. Functional tests run the real validation with tokens from `TestTokens` (`Testing.Integration`); clients are authenticated as `TestUsers.User01Active` (an administrator) by default (`authenticated: false` on `TestWebAppDependencyTests` opts out). Locally use `tools/create-dev-token.ps1` (`dotnet user-jwts`, see `development.md`). In development the AppHost also runs Keycloak (`DevelopmentKeycloak.cs`, users and clients in `Keycloak/desic-realm.json`) and sets it as the Api's `Authority`, so both kinds of token are accepted. It must never be deployed. Its users' password and the BFF's client secret are generated Aspire parameters (filled into the realm file through environment variables); never put secrets in source control, not even development ones.

A login is linked to a `User` by the token's issuer + subject (`UserIdentity`; never by email or username). `POST /v1/me` (`Users/Register/`) creates the user and the link; the controller gets the caller's `ExternalIdentity` from `IExternalIdentityReader` (subject claim set by `Authentication:SubjectClaimType`, default `sub`). `RegisterUser` is deliberately separate from `CreateUser` so that admin-only properties can't be self-assigned. Each request looks up the linked user (`GetCurrentUserRequest`, not cached) and stores it in the scoped `CurrentUserAccessor`, the Api's `ICurrentActor`; it must not depend on the DbContext (circular through the interceptor). 403 responses carry a problem type (`ProblemTypes`): not registered, not active, or permission required.

Profile claims (name, locale, email, phone; `IExternalIdentityReader.ReadProfile`) fill the person on registration. `RegisterUser` also carries the browser's locale and time zone, which fill in what the token doesn't have: they are the user's own values and not part of the hash, and an invalid one is ignored. `UserIdentity.ProfileHash` and `ProfileTokenIssuedOn` record which profile (and the token's `iat`) was applied last for that login. After the user is known, `RegisteredUserAuthorizationHandler` sends `SyncPersonFromLoginRequest` only when the token's profile has another hash and the token is strictly newer (a token without a usable `iat` only when the login never applied a profile; a login that never applied one and sends no values changes nothing), so requests with unchanged claims or an older token read and write nothing extra. The sync reads the person before the login and gives the person a new version whenever it saves the login's profile state (also when no value changed, which invalidates its ETag once per changed profile), so that an older token whose sync read both rows earlier fails on the version and can't overwrite a newer one. A failing sync is logged and never changes the outcome of the request (the requirement loop runs after it); only cancellation propagates (`OperationCanceledException`, or any exception once the request is cancelled, because SqlClient sometimes reports a cancelled query as a `SqlException`).

### Authorization

Permissions are string constants in code (`Domain/Authorization/Permissions.cs`; also add new ones to `All`, never rename or reuse a value). Users get them from roles (`UserRole` → `Role` → `RolePermission`) and directly (`UserPermission`); they only add up, there are no denials. Endpoints check permissions, never roles.

- Every endpoint states who can call it in exactly one way (`Api/Common/AccessAttributes.cs`): `[RequirePermission(Permissions.X.Y)]`, `[AnyRegisteredUser]`, the `ValidTokenPolicy`, or `AllowAnonymous`. `EndpointAccessTests` fails otherwise. Registration is open, so `[AnyRegisteredUser]` means almost anyone. Add new endpoints to the functional `PermissionTests`.
- `GetCurrentUserRequest` loads the permissions for every request (not cached). All checks go through `CurrentUser.HasPermission`. Use cases that need the caller get `CurrentUser` in their request; a failed check returns `PermissionRequiredError` (403). Rules that depend on the record belong in the handler.
- The `Administrator` system role has every permission in code, without `RolePermission` records, and can't be changed or deleted. `CurrentUser.IsAdministrator` is only for rules about administrators themselves.
- Nobody can give out what they don't have (`PermissionGrants`): this applies to direct permissions, adding one to a role, and giving someone a role. Only administrators can add or remove administrators, and the last one who can sign in (`QueryAdministratorUserIds`) can't be removed, disabled or deleted (`AdministratorRules.CheckNotLastAdministratorAsync`).
- Roles and grants are soft deleted, so the records double as history. Soft deleted records must never grant access: join `Roles` to exclude deleted roles, and never use `IgnoreSoftDeleteFilter` in a query that decides access, unless it refuses deleted records itself (like the one that finds the current user). It only applies to the table that it is called on, but everywhere in the query: when that reads the same table twice, both show deleted records, unless the other one has `DeletedOn == null`.
- Use cases return deleted items only through `WithDeleted` (`Application/Authorization/DeletedItemsQueries.cs`), which checks the `...ReadDeleted` permission and logs who asked. The one exception is the contact details of a deleted person: `GetPersonByIdRequestHandler` reads them in their own query with `IgnoreSoftDeleteFilter`, and only takes the ones with the same deleted date as the person. Other tables in the query of `WithDeleted` still leave out deleted records. Only use `IgnoreSoftDeleteFilter` there for a record that can't be deleted without the item (the person of a user, and the other way around), not for what can also be removed earlier (e.g. the roles of a user), otherwise removed ones show up. `DeletedItemsQueriesTests` has a list of every use of `WithDeleted` and `IgnoreSoftDeleteFilter`: check what its comment says before adding one.
- Contact values (`EmailAddress`, `PhoneNumber`) never identify a login, link accounts or grant anything; anything security-relevant uses only `IsVerified` rows.
- The first administrator comes from configuration (`Databases:Application:Seeding:Administrator`, applied by `AdministratorSeeder` while there is no administrator who can sign in; in development the default `create-dev-token.ps1` login, plus Keycloak's `developer` through `AdditionalLogins`). It must be seeded after the test data, because the fast method skips the test users once any user exists.

### Audit values and time

Created/Modified audit values (`*By*`, `*On`) are filled in on save by `AuditingInterceptor` (Infrastructure), using `ICurrentActor` (the calling user in the Api; the System label elsewhere or when there is no user) and the injected `TimeProvider`. Use cases should not set them. Values set explicitly in the unit of work are kept (added: only filled while `*On` is default; modified: only if `ModifiedOn` was not changed), which is how seeding records the seeding Process as the actor. The interceptor also turns the removal (`DbSet.Remove`) of an `ISoftDeletable` entity into a soft delete, filling in its Deleted values. Bulk `ExecuteUpdate`/`ExecuteDelete` bypass the interceptor, so `ExecuteDelete` really deletes. Get the current time from `TimeProvider`, not `DateTime.UtcNow`; the Domain `EntityExtensions.Set*By` methods take `on` explicitly.

Every date with a time (`DateTime`) is in UTC in the database and the api, and only the frontend converts it, to the time zone of the user. Saving one that isn't marked as UTC, or comparing a column to it, throws (`SetUtcValueConverterForAllDateTimeProperties`). `UtcDateTimeModelBinder` (Api) reads every `DateTime` in an address, converts it to UTC, and refuses any notation but `2026-12-09T15:05:00Z` (or with another offset) with a 400; use `DateTime` for such a parameter, not `DateTimeOffset`. Dates without a time (`DateOnly`) are never converted. See "Dates" in `new-entity.md`, also for an endpoint that accepts a date and for future appointments.

### Updates and concurrency

Entities that can be edited implement `IVersioned` (currently `User` and `Person`; `Person`'s version also covers its email addresses and phone numbers, enforced by `AuditingInterceptor` through `IPersonDetail`), which protects them against lost updates. `Version` is a concurrency token (set for every `IVersioned` entity by `SetConcurrencyTokenForAllVersionedEntities`) and gets a new value on every save from `AuditingInterceptor`, because Sqlite has no `rowversion`. `ExecuteUpdate` bypasses this, so it must change the version itself.

- `Users/Update/` is the example: load with `AsTracking()`, compare the request's `Version`, save, and turn a `DbUpdateConcurrencyException` into a `VersionMismatchError` (412).
- In the Api the version is only in the `ETag` header, not the body: `[ReturnsETag]` (documents it) plus `HttpContext.AddResponseHeaderETag`. Changes require it in `If-Match`, read with `TryReadIfMatch`: missing → 428; `*`, lists and anything else that isn't one of our ETags → 400.
- Updates are `PUT` with all editable values, no `PATCH`. Values with their own rules (e.g. disabling a user) get their own endpoint instead. Only administrators can change a user who is an administrator (`AdministratorRules.CheckCanChangeUserAsync`).
- Changes that don't depend on the other values (disabling, enabling and deleting a user) don't need `If-Match`, and return a 409 if the record was changed at the same moment (`UserErrors.ChangedConcurrently`). Disabled users keep their login, roles and permissions for when they are enabled again. Deleting a user is permanent: there is no restore, and their username and login remain reserved.

### Identifiers

All entity IDs are `Guid`, generated sequentially. SQL Server uses a custom generator matching EF Core's `SequentialGuidValueGenerator`; other providers use `Guid.CreateVersion7()` (UUIDv7). Generate via `_dbContext.CreateSequentialGuid()` — do not call `Guid.NewGuid()` for entity IDs.

### Database users (SQL Server only)

The template models three distinct DB principals with different privileges, configured under `Databases:Application:SqlServer:{Api,Initialization,Migrations}:ConnectionBehavior:Password`:
- **Api** — write only to the app schema, read elsewhere, no DDL.
- **Migrations** — DDL + DML on the application database.
- **Initialization** — server-level setup.

Functional tests authenticate as these restricted users, so privilege regressions surface quickly. Sqlite does not support users/schemas, so this does not apply there.

## Testing layers

Test projects follow `<Project>.Tests.{Unit|Integration|Functional}` naming, with a matching `Type` trait used by the filters above.
- **Unit** — isolated; dependencies mocked. May use EF Core in-memory/Sqlite where DbContext mocking is impractical (grouped as Unit for speed). Unit projects run in xunit's full parallelization mode (`[assembly: Parallelization(Mode = ParallelMode.All)]`), so tests within a class and individual theory rows run concurrently: write tests directly in the test class, keep them free of shared mutable/static state, and keep test method names unique (no overloads).
- **Integration** — real database via the `Testing.Integration` library.
- **Functional** — end-to-end through API endpoints, as a restricted DB user (`Bff.Tests.Functional` uses no database; it replaces the identity provider, api and frontend). Every response received through `TestWebAppDependencyTests.HttpClient` is compared to the OpenAPI document (`OpenApiContractHandler`), so an undocumented status code, property, etc. fails the test.

`Testing.Integration` builds a seeded database **template** once per run (initialize → migrate → seed), then derives each test's isolated database from it: Sqlite copies the file; SQL Server restores from a backup (local) or clones a container image (`UseContainer == true`). Provider is selected by the `DbProvider` config value; Docker is required unless using Sqlite or local SQL Server.

The **frontend** tests (`src/web`, Vitest + Testing Library + MSW in jsdom) are next to the code and not part of `dotnet test`. Find elements by role or label, and state api responses with `server.use` instead of mocking `api.ts` or `useApi.ts` (`src/web/README.md`). The **end-to-end** tests (`src/web/e2e`, Playwright) run against the AppHost with the built frontend (`Frontend:UseBuiltFiles`), real Keycloak and a new Sqlite database; only use them for what the other tests can't verify.

## Working with migrations

Provider libraries each own their migrations. When the model changes, add a migration to **every** active provider with a shared name. Requires the `dotnet-ef` global tool.

```powershell
dotnet ef migrations add <Name> --no-build --context ApplicationDbContext --project ./src/Infrastructure.Data.Sqlite
dotnet ef migrations add <Name> --no-build --context ApplicationDbContext --project ./src/Infrastructure.Data.SqlServer

# Check for un-migrated model changes
dotnet ef migrations has-pending-model-changes --no-build --context ApplicationDbContext --project ./src/Infrastructure.Data.Sqlite
```

Before migrations are in real use, `./tools/migrations-squash-all.ps1` deletes and recreates the `Initial` migration; existing local databases must then be deleted. See `migrations.md` for script/apply/revert commands.

## Adding a new entity

Follow `new-entity.md` precisely — it spans Domain (`SystemEntityTypes`, entity class implementing `IStaticEntityType`), Application (`IApplicationDbContext` DbSet, `LogEvents` region), test contexts, Infrastructure (`*Configuration` + `ApplicationDbContext` registration), a migration per provider, permissions for its endpoints, and its pages in the frontend. DbSet properties are kept alphabetized; `LogEvents` entries are organized in per-entity regions with offset constants.

## Conventions

- Code style is enforced by a solution-wide `.editorconfig` (near-identical to Microsoft's reference). CI runs `dotnet format --verify-no-changes` and fails on any deviation — run the format verification before considering work done.
- Code analysis uses `AnalysisMode` `Recommended` (`Directory.Build.props`) plus `SonarAnalyzer.CSharp` (a `GlobalPackageReference` in `Directory.Packages.props`). CI builds with `-p:TreatWarningsAsErrors=true`, so fix every build warning; turn a rule off in `.editorconfig` (with the reason) only if it isn't useful for this solution, and use a `#pragma` for a single exception.
- Logging uses `LogEvents` integer event IDs (defined per-entity in `Application/Common/LogEvents.cs`).
