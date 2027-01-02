# Tests
In visual studio, can use the Test Explorer to execute any desired tests. Can also use its group by functionality to easily execute only the desired types of tests: Unit, Integration, Functional.

Can also execute the tests from a terminal in the top level solution directory using a command such as:
```
dotnet test
```
```
dotnet test --ignore-exit-code 8 -- --filter-trait "Type=Unit"
# --ignore-exit-code 8 ===> so errors will not be generated if 0 tests are found for a specific test project due to the trait filter
```

The integration and functional tests need database passwords in your user secrets. Create them once with [create-user-secrets.ps1](../tools/create-user-secrets.ps1) (see [development.md](../docs/development.md#secrets)).

There is also [dotnet-test-with-coverage-report.ps1](../tools/dotnet-test-with-coverage-report.ps1) which demonstrates how to execute all tests generating a code coverage report. It requires [ReportGenerator](https://github.com/danielpalme/ReportGenerator) (`dotnet tool install --global dotnet-reportgenerator-globaltool`). Afterward can view the report in a browser by navigating to the created coverage-report/index.html file.

## Unit Tests
Unit tests validate an individual unit (e.g. function, method, class) works in isolation. Any external dependencies should be mocked or stubbed. In some cases in-memory database providers (entity framework core / sqlite) are used since mocking DbSets / DbContexts have various issues and do not support all types of operations. Such tests may technically be integration tests (or closer to them depending on how many other dependencies are mocked), but since they execute significantly faster, grouping them with unit for performance reasons makes sense. Unit test projects have the naming convention `*.Tests.Unit` where `*` is the name of the project containing the unit being tested.

Unit test projects use xunit's full parallelization mode (`[assembly: Parallelization(Mode = ParallelMode.All)]` in each project's `AssemblyInfo.cs`), so all tests run in parallel, including tests within the same class and individual theory rows. Unit tests must therefore be fully isolated (no shared mutable or static state).

## Integration Tests
Integration tests validate multiple units/modules work when combined as a group. These often use real (or production-like) dependencies. For example many of these use a fully functional database as opposed to an in memory one that may not accurately reflect production behavior. Integration test projects (that are not functional tests) have the naming convention `*.Tests.Integration` where `*` is the name of the project containing the module being tested.

## Functional Tests
Functional tests are a specific type of integration test that validate the module works from the end-user's perspective according to any applicable business requirements, e.g. testing an API endpoint end to end. These often require a fully running (or nearly complete) system and environment. Functional tests have the naming convention `*.Tests.Functional` where `*` is the name of the project containing the module being tested.

Every response to the `HttpClient` of [TestWebAppDependencyTests](Api.Tests.Functional/TestWebAppDependencyTests.cs) is also compared to the api's OpenAPI document (see [OpenApiContractHandler.cs](Api.Tests.Functional/TestSupport/OpenApiContractHandler.cs)), so a test fails if an endpoint returns something that isn't documented, e.g. a status code or property.

Each test waits until the api reports ready (`/v1/healthz/ready`), so startup tasks added to [StartupBackgroundService](../src/Api/BackgroundServices/StartupBackgroundService.cs) have completed before its first request.

Functional tests run the api's real access token validation without an identity provider. Requests are authenticated as an active seeded user who is an administrator by default, and [TestTokens](Testing.Integration/Http/TestTokens.cs) can create tokens for other cases (e.g. unregistered, inactive, or deleted users). [PermissionTests](Api.Tests.Functional/PermissionTests.cs) verifies that each endpoint requires its permission, so add new endpoints there. It fails when you forget one, except for a permission that only the use case checks.

The functional tests of the BFF need no database or Docker. They go through the real login, while the identity provider, the api and the frontend are replaced (see [BffTests](Bff.Tests.Functional/TestSupport/BffTests.cs)).

## Frontend Tests
The tests of the [frontend](../src/web/README.md#tests) are not part of `dotnet test`. Run them with `npm test` in `src/web`, and the [end-to-end tests](../src/web/e2e/README.md) of the complete application with `npm run test:e2e`.

## When A Use Case Changes
A use case is usually tested in three places, each for something else. After changing one, check all three, because the other two can still pass while they no longer test what matters:

- **Unit** (`Application.Tests.Unit`): every outcome of the handler and its validator, also the ones that are hard to get with a real database, such as someone else saving at the same moment.
- **Integration** (`Application.Tests.Integration`): the same handler with a real database, for what a mock can't show: queries, unique indexes, collations and transactions. Run these with Sqlite and with SQL Server (`DbProvider`, see [Testing.Integration](Testing.Integration/README.md)). The workflow does both, also for the functional tests of the api.
- **Functional** (`Api.Tests.Functional`): the endpoint, with its status codes, headers, permission and problem types.

## Test Database
During unit tests the database is either mocked or an in memory provider is used. For integration tests (including functional) an actual database is used. See the Testing.Integration project [readme](Testing.Integration/README.md) for more information on this.