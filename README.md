# Desic Solution Template

This is a template for a new .net api following recommended/best practices. The entity types included are fairly basic and not particularly interesting. The main purpose of this repository is to provide a solid starting point (or reference) for new projects with a bunch of the initial setup and boilerplate code already implemented. It also includes some example implementations and a robust testing framework to help ensure that all code is well tested and follows the established patterns and practices.

## Documentation
- [Starting a new solution with this template](docs/using-this-template.md): copying it, replacing the name, and what to decide
- [Quickstart - Development](docs/development.md): what to install, running the application, working in several checkouts, and updating packages
- [Architecture](docs/architecture.md): the projects, what happens to a request, and adding a database provider
- [Decisions](docs/decisions.md): why the solution is made like this, and what that costs
- [Adding a new entity](docs/new-entity.md), and [its pages](docs/new-entity-frontend.md) in the frontend
- [Migrations](docs/migrations.md): creating, applying and reverting them
- [Authentication](docs/authentication.md): the identity provider, access tokens and their claims
- [Users and permissions](docs/users-and-permissions.md): what each permission allows, and reading deleted items
- [Maintenance](docs/maintenance.md): making the system read-only, taking it down, restoring the database and undoing a release
- [Deployment](docs/deployment.md): the order, the settings and the network
- [Tests](test/README.md)

Projects with a readme of their own: [Api](src/Api/README.md), [AppHost](src/AppHost/README.md), [Application](src/Application/README.md), [Bff](src/Bff/README.md), [Domain](src/Domain/README.md), [Infrastructure](src/Infrastructure/README.md), [Infrastructure.Data.Sqlite](src/Infrastructure.Data.Sqlite/README.md), [Infrastructure.Data.SqlServer](src/Infrastructure.Data.SqlServer/README.md), [Infrastructure.Tools.DbUpdater](src/Infrastructure.Tools.DbUpdater/README.md), [ServiceDefaults](src/ServiceDefaults/README.md), [web](src/web/README.md) and [Testing.Integration](test/Testing.Integration/README.md).

## Design
- Aspire support for simplifying setup and development process
- Follows domain driven design (DDD) and clean architecture principles similar to: [ardalis/CleanArchitecture](https://github.com/ardalis/CleanArchitecture), [jasontaylordev/CleanArchitecture](https://github.com/jasontaylordev/cleanarchitecture), [microsoft-next-level-boilerplate](https://devblogs.microsoft.com/microsoft-frontier-company-engineering/next-level-clean-architecture-boilerplate/)
- Independent of a specific database provider. Can be customized to work with any major database provider with minimal changes. Two examples, `Sqlite` and `SqlServer`, are currently included. For another one, see [Adding a Database Provider](docs/architecture.md#adding-a-database-provider).
- Robust [testing framework](test/README.md) with a high degree of code coverage and multiple types: Unit, Integration, and Functional
- Designed with vertical slicing in mind, e.g.
  - [Domain/EntityTypes](src/Domain/EntityTypes)
  - [Application/EntityTypes](src/Application/EntityTypes)
  - [Infrastructure.Data/EntityTypes](src/Infrastructure/Data/EntityTypes)
  - [Api.Controllers.V1.EntityTypesController.cs](src/Api/Controllers/V1/EntityTypesController.cs)
    - Could be modified to a [minimal api](https://learn.microsoft.com/en-us/aspnet/core/fundamentals/minimal-apis?view=aspnetcore-10.0) or [fast endpoint](https://fast-endpoints.com) implementation if segregating each action is desired
  - [Api.Controllers.V1.EntityTypes.http](src/Api/Controllers/V1/EntityTypes.http) - example [requests](docs/development.md#sending-requests) for its endpoints
  - [web/entity-types](src/web/src/entity-types) - the [frontend](src/web/README.md#folders) has a folder per entity too
- [Authentication](docs/authentication.md) by any external identity provider that issues JWT access tokens for the api (e.g. Entra, Okta, Auth0, Keycloak), chosen by configuration and not needed for local development or testing
- Browser login with a [backend-for-frontend](src/Bff/README.md) (BFF), which keeps the tokens out of reach of scripts in the browser
- A minimal [frontend](src/web/README.md) (React and TypeScript) as an example of using the api: sign in, register, edit your own details, see your own access, choose a theme and other preferences, view lists of countries, entity types, labels, people, processes, users and roles, view a single entity type, label, person, process, user or role, add, change and delete people, change, disable and delete users, add, rename and delete roles, and change several roles and permissions of a user, or several permissions of a role, and save them together, and make the system read-only or take it down
- [Authorization](docs/users-and-permissions.md#permissions) with permissions that users get through roles or directly
  - permissions are defined in code and checked per endpoint, roles are data that can be managed with the api
  - a test fails for any endpoint that doesn't state who can call it
- [Protection against lost updates](src/Api/README.md#preventing-lost-updates) (optimistic concurrency) using the standard `ETag` and `If-Match` headers, which works the same for every database provider
- Includes support for multiple different types of database authentication, e.g.
  - dedicated api database user with restricted access: no ddl and write access only to a specific schema in the application database (read only elsewhere)
  - dedicated migrations database user with more permissive access: ddl and dml permissions to the application database
  - currently implemented by the functional testing framework so any potential issues with new code should be identified quickly
  - note that this is not supported by the Sqlite infrastructure as it does not support database users, schemas, etc.
- Solution-wide [.editorconfig](.editorconfig) nearly identical to [Microsoft's example](https://learn.microsoft.com/en-us/dotnet/fundamentals/code-analysis/code-style-rule-options#example-editorconfig-file) to assist with coding consistency
  - [dotnet-format-verification.ps1](tools/dotnet-format-verification.ps1) can be manually executed to quickly identify non-compliant code
  - dotnet format verification is automatically executed as part of the CI process and will fail if any non-compliant code is identified
- Microsoft's [recommended code analysis rules](https://learn.microsoft.com/en-us/dotnet/fundamentals/code-analysis/overview) and the default ones of [SonarAnalyzer.CSharp](https://www.nuget.org/packages/SonarAnalyzer.CSharp) are build warnings, with the exceptions defined in [.editorconfig](.editorconfig)
  - any warning fails the CI build, except for vulnerable packages (a new advisory should not fail unrelated changes)
- Includes github workflow [build-test-publish.yml](./.github/workflows/build-test-publish.yml) which runs on pull requests to main (and can be run manually)
  - build with release configuration
  - performs code format verification against the defined [.editorconfig](.editorconfig) ruleset
  - shows a warning if the frontend uses npm packages with known vulnerabilities
  - lints and builds the frontend
  - executes all tests, and the ones that can use either database with both SQL Server and Sqlite
  - generates a test code coverage report
  - optionally publishes the api, bff (including the built frontend) and dbupdater projects
  - uploads the test results, code coverage report, [OpenAPI document](src/Api/README.md#openapi-document), and optionally published project files as workflow artifacts
  - verifies that the container images of the api, bff and dbupdater can be built, and that they start with a new SQL Server database (they are not stored)
  - runs the [end-to-end tests](src/web/e2e/README.md) of the complete application in Chromium and Firefox, and uploads their reports
- Multiple [health checks](https://learn.microsoft.com/en-us/aspnet/core/host-and-deploy/health-checks) implemented with [test coverage](test/Api.Tests.Functional/HealthCheckTests.cs)
  - The health report includes some build information for easy correlation with the CI/CD process and source control history
    - whether the build was performed by CI or not
    - git commit hash
    - github build id, number, and attempt
    - the bff and dbupdater assemblies contain the same information; all of them also contain the git ref, which is not in the health report because branch names should not be public
    - the version, which includes the build id and commit hash, is also part of all telemetry (`service.version`) and logged by the dbupdater
    - the container images built by the workflow contain the same information, also as [labels](https://github.com/opencontainers/image-spec/blob/main/annotations.md) (`docker inspect`)
    - such information can be extremely helpful when troubleshooting build & deployment related issues
- No sensitive data checked into source control
  - for development Aspire generates the passwords it needs, while tests and projects started without it use [user secrets](https://learn.microsoft.com/en-us/aspnet/core/security/app-secrets)
  - other environments would use the desired secret manager, e.g. azure keyvault
  - see the [development guide](docs/development.md) for more information
- The [Guid](https://learn.microsoft.com/en-us/dotnet/api/system.guid) datatype is used for all entity identifiers with a sequential (i.e. embedded timestamp) generation method
  - For Sql Server the [generation method](src/Shared/Extensions/GuidExtensions.cs) is essentially the same as EF Core's [SequentialGuidValueGenerator](https://github.com/dotnet/dotnet/blob/main/src/efcore/src/EFCore/ValueGeneration/SequentialGuidValueGenerator.cs)
    - Note: most of these ids don't have the [variant](https://www.rfc-editor.org/rfc/rfc9562#name-variant-field) of the RFC, the same as with EF Core, so a client that checks it refuses them
  - For all other databases [Guid.CreateVersion7](https://learn.microsoft.com/en-us/dotnet/api/system.guid.createversion7) is used which adheres with [UUIDv7](https://www.rfc-editor.org/rfc/rfc9562#name-uuid-version-7)
    - Note: Sql Server does not currently support sorting UUIDv7 correctly
  - The ids that are fixed in the code (e.g. [SystemEntityTypes](src/Domain/EntityTypes/SystemEntityTypes.cs)) and those of the test data are [UUIDv8](https://www.rfc-editor.org/rfc/rfc9562#name-uuid-version-8)
- An [OpenAPI document](src/web/openapi.json) for developers of other systems, [generated](https://learn.microsoft.com/en-us/aspnet/core/fundamentals/openapi/aspnetcore-openapi) from the code, with Swagger UI in development
  - It has a general text, and says for each operation what it does, which permission it needs and what its errors mean, see [where to find it](src/Api/README.md#openapi-document)
  - Tests check that every operation, parameter and error has a text, and that the answers of the api agree with the document
- Extensive common infrastructure for promoting consistency and simplifying implementation ([DRY principle](https://en.wikipedia.org/wiki/Don%27t_repeat_yourself))
  - [Domain.Common](src/Domain/Common)
  - [Application.Common](src/Application/Common)
    - Includes [pagination, ordering, and filtering](src/Application/Common/Infrastructure) infrastructure - here is an example implementation
      - [QueryableExtensions](src/Application/Common/Extensions/QueryableExtensions.cs) - `ToListResultAsync<T>`
        - no implementation required - easy and consistent pagination
      - [Iso3166CountriesFilter](src/Application/Iso3166Countries/Iso3166CountriesFilter.cs)
        - defines the supported filtering options (included in openapi documentation)
        - derives from [ModifiableFilter](src/Application/Common/Models/ModifiableFilter.cs), which has the filters that the lists of modifiable entities share (by id, and by when and by whom an item was created and modified)
      - [Iso3166CountriesOrderingProperty](src/Application/Iso3166Countries/Iso3166CountriesOrderingProperty.cs)
        - defines the supported ordering properties (included in openapi documentation)
      - [Iso3166CountriesOrderer](src/Application/Iso3166Countries/Iso3166CountriesOrderer.cs)
        - maps ordering properties above (i.e. enum values) to the actual properties
        - multiple ordering properties/directions are supported up to a defined maximum (currently 3)
        - derives from [ModifiableOrderer](src/Application/Common/Infrastructure/ModifiableOrderer.cs), which connects the orders that the lists of modifiable entities share (by id, and by when an item was created and modified)
        - every list has a fixed order: the id ([BaseOrderer](src/Application/Common/Infrastructure/BaseOrderer.cs)), or something else that is unique, is added as the last one, so that no item is repeated or missing between pages
      - [QueryableExtensions](src/Application/Iso3166Countries/QueryableExtensions.cs) - `ApplyFilter` `OrderBy`
        - easy and consistent filtering/ordering
      - [ListIso3166CountriesRequestHandler](src/Application/Iso3166Countries/List/ListIso3166CountriesRequestHandler.cs) - see `ApplyFilter` `OrderBy` and `ToListResultAsync` calls
      - [Iso3166CountriesControllerTests](test/Api.Tests.Functional/Controllers/V1/Iso3166CountriesControllerTests.cs) - example functional tests
  - [Infrastructure.Data.Common](src/Infrastructure/Data/Common)
  - [Api.Common](src/Api/Common)
  - [Testing.Integration](test/Testing.Integration) - used by all integration/functional test projects except the one of the BFF, which needs no database

## License
[MIT](LICENSE): use it for anything, as long as the copyright notice and the license text stay with it. These data files come from others and have their own terms:

| Data | License |
|---|---|
| [Countries](src/Infrastructure/Data/Iso3166Countries/README.md#license) | [Unicode-3.0](src/Infrastructure/Data/CldrLocales/LICENSE.txt) |
| [Locales](src/Infrastructure/Data/CldrLocales/README.md) | [Unicode-3.0](src/Infrastructure/Data/CldrLocales/LICENSE.txt) |
| [Time zones](src/Infrastructure/Data/IanaTimeZones/README.md#source) | public domain |
