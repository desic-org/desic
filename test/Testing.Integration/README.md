# Integration Testing Library

Most integration tests require a database provider. The provider is set using the configuration element `DbProvider` which currently supports the following values.
- `Sqlite`
- `SqlServer`

The tests of `Infrastructure.Data.SqlServer` and some of the DbUpdater always use SQL Server, whatever `DbProvider` is.

The settings for all test projects are in [appsettings.Test.json](appsettings.Test.json). User secrets and environment variables replace them, e.g. `DbProvider=Sqlite` for one run.

## Required Tools

[Docker Engine](https://docs.docker.com/engine/install/) or [Docker desktop](https://www.docker.com/products/docker-desktop/)
- Used when `DbProviders:SqlServer:UseContainer == true` (the default), by every test that uses SQL Server

Locally running SQL Server such as [LocalDB](https://learn.microsoft.com/en-us/sql/database-engine/configure-windows/sql-server-express-localdb) or [SQL Server Express](https://www.microsoft.com/en-us/sql-server/sql-server-downloads)
- Used instead when `DbProviders:SqlServer:UseContainer == false`
- `ConnectionStrings.SqlServer` must be set properly in [appsettings.Test.json](appsettings.Test.json) to connect to the local server's master database

## Seeded Test Databases
At the very beginning of the test run of a project with seeded databases a database "template" is created (using an [xunit assembly fixture](https://xunit.net/docs/shared-context#assembly-fixture)) which performs the following steps for the application database:
1. create the database with its users (only SQL Server)
2. migrations, and access for the api
3. seeding

Then this template is used to create any seeded databases used by tests. Using this flow the steps above are performed only once per test project which should help performance-wise when the number of tests grow. Also this mimics production behavior, including certain tests authenticating to the database as users with restricted access, which should help identify any potential issues. The exact method for creating the test database from the template depends on the configuration.

### Sqlite
- `DbProvider == Sqlite`

With the above configuration setting a local Sqlite database is used. Each test database is created from the template simply by copying the database template file. The template and test databases have a guid component as part of their name to prevent database name conflicts and allow multiple test databases to be used in parallel. All template and test database files are stored locally in a temporary directory and cleaned up at the end of the test run.

### SqlServer
- `DbProvider == SqlServer`

With the above configuration setting all tests of a test project share one sql server, and each test class has its own database on it. Near the end of the template creation process its database is backed up. Then each test database is restored using this backup. The template and test databases have a guid component as part of their name to prevent database name conflicts and allow multiple test databases to be used in parallel. The database template and any test databases are dropped at the end of the test run which should also remove their underlying database files (e.g. *.mdf, *.ldf).

Because the server is shared, a test should not change its settings. If a test creates a login, give it a unique name and drop it afterwards.

A test that needs an empty database creates it with `EmptyDatabaseSqlServerBasedOnConfig`. Its test project should define `SqlServerBasedOnConfig` as an assembly fixture, which is that shared server.

#### Local
- `DbProviders:SqlServer:UseContainer == false`

With the above configuration setting a locally running sql server is used, which all test projects share. You can set it for all checkouts on your computer in your user secrets (see [development.md](../../docs/development.md#working-in-several-checkouts)). The template backup (\*.bak) is stored locally in a temporary directory and deleted at the end of the test run.

#### Container
- `DbProviders:SqlServer:UseContainer == true`

With the above configuration setting each test project starts one container, using the `DbProviders:SqlServer:ContainerImage` value. In a project with seeded databases it starts at the very beginning, because the template needs it. In a project with only empty databases it starts when the first test needs it, so tests that don't use sql server also work without Docker. The template backup is stored in the container. The container is removed at the end of the test run.

#### Databases that aren't contained
- `Databases:Application:SqlServer:Initialization:Contained == false`

By default the databases are [contained](https://learn.microsoft.com/en-us/sql/relational-databases/databases/contained-databases): their users have a password in the database itself. With the above configuration setting the users have a login of the server instead. Use this with containers, because all test projects would share these logins on a local server.
