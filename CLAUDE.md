# CLAUDE.md

This file provides guidance to Claude Code (claude.ai/code) when working with code in this repository.

## What This Is

Desic is a .NET solution **template**: a starting point for new APIs that follow DDD and Clean Architecture, with a React frontend. The entity types in it are deliberately minimal; the value is the boilerplate, the infrastructure and the testing framework. It targets **.NET 10**, and only moves to versions with long-term support (LTS). The solution file is `Desic.slnx`.

## Rules per Topic

The rules for one topic are in a file of their own. Claude Code loads it by itself when a file that it is about is opened (or read with e.g. `cat`), **but not for a search, or for a change with a command such as `sed -i`**. So read the file yourself before you plan, review or change something about its topic without opening such a file.

| File | About |
|---|---|
| `.claude/rules/use-cases.md` | slices, the mediator, results, validation, and lists with their filters and order |
| `.claude/rules/api.md` | controllers, dates in addresses, `ETag`, and the OpenAPI document |
| `.claude/rules/authentication.md` | access tokens, logins and users, profile claims, Keycloak |
| `.claude/rules/authorization.md` | permissions, who can call an endpoint, administrators, giving access, deleted records |
| `.claude/rules/saving.md` | who and when, dates, ids, versions and updates |
| `.claude/rules/system-mode.md` | the modes read-only and down |
| `.claude/rules/database.md` | providers, text comparison, migrations, seeding, the users of the database |
| `.claude/rules/bff.md` | the backend-for-frontend |
| `.claude/rules/tests.md` | the layers of tests and their databases |
| `src/web/CLAUDE.md` | the frontend |

The documents for people are listed in `README.md`: `docs/architecture.md` explains how the parts work together, and `docs/decisions.md` why. When a change makes a rule or a document untrue, change that in the same commit. Put a new rule in the file of its topic, and only here when it always counts.

## Rules That Always Count

Access and secrets:

- Every endpoint states who can call it, and checks permissions, never roles. There is no switch to turn authentication off, and there won't be one.
- A login is found by the issuer and subject of its token, never by email address or username.
- Nobody can give access that they don't have themselves. The rules for this are only in `PermissionGrants` and `UserAccessChanges`.
- A soft deleted record never grants access. Every query says itself what to do with deleted records (`WhereNotDeleted()`), and one that doesn't is refused when it runs. Read the comment in `DeletedItemsQueriesTests` before using `IncludingDeletedUnchecked` or `WithDeleted`.
- Only a permission to look at something may have an action that starts with `read`, because the frontend keeps those while the system is read-only.
- `ISavedWhileReadOnly` is never for something that decides access, and `[AllowWhileDown]` only for the two actions of the status.
- No secret in source control, also not one for development. No password or complete connection string in a log or an error, only the name of the setting.
- The browser never gets a token, and an answer of `/api` is never compressed.
- Keycloak is only for development and is never deployed.

Code:

- `ExecuteUpdate`, `ExecuteDelete` and sql commands skip the audit values, the version, the soft delete and the check of the mode. Read the comment in `UncheckedChangesTests` before using one.
- A `///` comment on an action, a model or an enum gets published in the OpenAPI document for other developers. Use `//` for everything about how the code works.
- The time comes from `TimeProvider`, and an id from `_dbContext.CreateSequentialGuid()`.
- The mediator is **DispatchR**, not MediatR. Their signatures differ.
- Don't work around the protections in `src/web/.npmrc` without asking.
- A migration has to work with the previous version of the Api. `--target-migration` of the DbUpdater deletes data and never becomes a setting.

## Common Commands

All commands run from the top-level solution directory (PowerShell), and those with `npm` in `src/web`. The `tools/*.ps1` scripts work from any directory.

```powershell
# Build
dotnet build Desic.slnx

# Test (Microsoft.Testing.Platform runner, configured in global.json)
dotnet test
dotnet test --ignore-exit-code 8 -- --filter-trait "Type=Unit"          # or Integration, or Functional
# --ignore-exit-code 8 prevents failures when a project has 0 matching tests for the filter

# Some tests of one project; without --project the path goes to the test hosts and zero tests run
dotnet test --project test/Application.Tests.Unit --filter "FullyQualifiedName~CreateUser"

# Tests with coverage report (writes coverage-report/index.html)
./tools/dotnet-test-with-coverage-report.ps1

# Code format verification (CI runs this; it fails the build on non-compliant code)
./tools/dotnet-format-verification.ps1   # = dotnet format Desic.slnx --verify-no-changes

# Migrations: add one with the same name to every provider, also with Infrastructure.Data.SqlServer (docs/migrations.md)
dotnet ef migrations add <Name> --no-build --context ApplicationDbContext --project ./src/Infrastructure.Data.Sqlite
dotnet ef migrations has-pending-model-changes --no-build --context ApplicationDbContext --project ./src/Infrastructure.Data.Sqlite

# Frontend (in src/web)
npm run dev      # vite dev server
npm run build    # tsc -b && vite build
npm run lint     # eslint (type-aware), and checks that src/api-types.ts and src/api-rules.ts are up to date
npm run generate # src/api-types.ts and src/api-rules.ts from openapi.json, after changing the api
npm test         # vitest, all tests once
npm run test:e2e # playwright, starts the complete application (needs Docker; one run at a time per checkout, and stop an AppHost of this checkout first if C# code changed)
```

## Running the Application

Start the **AppHost** (Aspire) with the profile `https`, and open the address of the `bff`. It starts everything in order: database → `db-updater` (runs until it is done) → `api` → `bff`, which also waits for `web` (the Vite dev server) and Keycloak.

- It generates the passwords that it needs and passes them on as environment variables. Tests, and projects started without Aspire, read the passwords of the database from user secrets (`tools/create-user-secrets.ps1`).
- Only one AppHost can run at a time on a computer, but tests can run in several checkouts at once, see `docs/development.md` (Working In Several Checkouts).
- `Api` and `Infrastructure.Tools.DbUpdater` can also be started directly, when a running and up-to-date database is already there.
- `DbProvider` chooses the database while running: `Sqlite` or `SqlServer` (the default of the Api). The AppHost starts the one that belongs to it, and passes the connection string to `db-updater` (as arguments) and `api` (as environment variables).

## Projects

Each layer only knows the ones below it: Domain ← Application ← Infrastructure ← Api. Each has an extension that registers its services (`AddDomain()`, `AddApplication()`, `AddInfrastructure()`), which `Api/Program.cs` calls. More is in `docs/architecture.md`.

- **Domain**: entities and rules that are always true. Entities derive from `BaseEntity` → `CreatableEntity` → `ModifiableEntity` → `SoftDeletableEntity`, and `SystemEntityTypes.cs` is the list of all entity types. An enum that the api sends has a `JsonConverter` attribute, the only kind of serialization attribute here. A `User` links to a `Person` (names and contact details), which can exist without a user.
- **Application**: the use cases, in a folder per entity and use case, and `IApplicationDbContext`.
- **Infrastructure**: `ApplicationDbContext`, the configuration of the tables, and seeding. `Infrastructure.Data.Providers` chooses the provider of the database, `Infrastructure.Data.Sqlite` and `.SqlServer` have the migrations, and `Infrastructure.Data.TestData` has the test data.
- **Infrastructure.Tools.DbUpdater**: creates, migrates and seeds the database, during development and when deployed.
- **Api**: controllers, authentication and authorization. **Bff**: signs the browser in and forwards its requests. **web**: the React frontend.
- **Shared**: small helpers. **ServiceDefaults**: telemetry, health checks and resilience. **AppHost**: starts everything during development.

## Adding a New Entity

Follow `docs/new-entity.md` precisely. It covers every project, a migration per provider, the permissions and the tests, and `docs/new-entity-frontend.md` covers the pages. Keep DbSet properties in alphabetical order, and `LogEvents` in a region per entity with the offset constants.

## Conventions

- `.editorconfig` has the code style. CI runs `dotnet format --verify-no-changes` and fails on any difference, so run the format verification before work is done.
- Code analysis uses `AnalysisMode` `Recommended` (`Directory.Build.props`) plus `SonarAnalyzer.CSharp` (`Directory.Packages.props`). CI builds with `-p:TreatWarningsAsErrors=true`, so fix every build warning. Turn a rule off in `.editorconfig` (with the reason) only if it isn't useful for this solution, and use a `#pragma` for a single exception.
- Logging uses the event ids of `Application/Common/LogEvents.cs`.
