---
paths:
  - "test/**/*"
---

# Tests

Test projects are named `<Project>.Tests.{Unit|Integration|Functional}`, with a `Type` trait of the same name. See also `test/README.md`.

- **When a use case changes, check its unit, integration and functional tests**, not only two of them.
- **Unit**: isolated, with mocks. EF Core in-memory or Sqlite is fine where mocking the DbContext is impractical.
  - These projects run everything in parallel (`ParallelMode.All`), also the tests within a class and the rows of a theory. So write tests directly in the test class, without shared state that changes, also not static.
  - Keep the names of test methods unique (no overloads).
- **Integration**: a real database through `Testing.Integration`.
- **Functional**: through the endpoints, as the restricted database user of the Api, so code that needs more rights fails here.
  - Every response that `TestWebAppDependencyTests.HttpClient` receives is compared to the OpenAPI document (`OpenApiContractHandler`), so an undocumented status code or property fails the test.
- **The queries of a test need a choice about deleted records too** (`WhereNotDeleted()` or `IncludingDeletedUnchecked()`), except with a mocked DbContext. So a mock doesn't notice a query without a choice, only a test with a real `ApplicationDbContext` does.
- A use case that leaves out deleted records needs a test with a deleted one.

## Test Databases

- `Testing.Integration` makes a seeded template once per test project (`SeededAppDatabaseTemplateBasedOnConfig`), and from it an isolated database for each test class. The tests of a class share it. Sqlite copies the file, SQL Server restores a backup.
- All tests of a project share one SQL Server (`SqlServerBasedOnConfig`): a container per test project if `UseContainer` is true, otherwise a local server. So a test must not change settings of the server, and a login that it creates needs a unique name.
- `DbProvider` chooses the provider. Docker is needed, unless you use Sqlite or a local SQL Server.
