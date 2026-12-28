# Entity Framework Migrations
All commands below assume a terminal in the top level solution directory. The entity framework cli tools are required and can be installed/updated using the following commands. The tools should be kept relatively up to date. A warning will likely be issued with an out of date version when creating a new migration.

The commands use `--no-build` to save time, so build the solution first (`dotnet build`). Otherwise they don't include your latest changes.

```powershell
# initial install
dotnet tool install --global dotnet-ef
# update to latest version
dotnet tool update --global dotnet-ef
```

## Determine If There Are Pending Model Changes
```powershell
dotnet ef migrations has-pending-model-changes --no-build --context ApplicationDbContext --project ./src/Infrastructure.Data.Sqlite
dotnet ef migrations has-pending-model-changes --no-build --context ApplicationDbContext --project ./src/Infrastructure.Data.SqlServer
```

## Create A Migration
Choose a (mostly) unique name for the migration, e.g. `InvoiceEntityAdded`, and execute a `dotnet ef migrations add` command for all active providers.

```powershell
dotnet ef migrations add <MigrationName> --no-build --context ApplicationDbContext --project ./src/Infrastructure.Data.Sqlite
dotnet ef migrations add <MigrationName> --no-build --context ApplicationDbContext --project ./src/Infrastructure.Data.SqlServer
```

### The Previous Version Has To Keep Working
Write a migration so that the previous version of the Api still works with it: first only add, and remove in a later release. For example, to remove a column, first release a version that doesn't use it, and only remove it in the release after that. A new column that is required needs a default value, because the previous version doesn't fill it.

When a release turns out to be wrong, going back is then only deploying the older Api, and nothing that was saved is lost. Otherwise its migrations have to be undone, see below.

## Migrations Script
```powershell
dotnet ef migrations script --no-build --context ApplicationDbContext --project ./src/Infrastructure.Data.Sqlite -o migration-sqlite.sql
dotnet ef migrations script --no-build --context ApplicationDbContext --project ./src/Infrastructure.Data.SqlServer -o migration-sqlserver.sql
```

## Applying Migrations To A Database
This would most likely not be done using the cli ef tools and rather the `DbUpdater` application or a migrations script. However ef tools commands below for reference. They only migrate and never seed, so run the `DbUpdater` afterward.

```powershell
dotnet ef database update --no-build --context ApplicationDbContext --connection "Data Source=./desic.db;" --project ./src/Infrastructure.Data.Sqlite
dotnet ef database update --no-build --context ApplicationDbContext --connection "Server=(localdb)\MSSQLLocalDB;Database=Desic;Trusted_Connection=True;" --project ./src/Infrastructure.Data.SqlServer
```

## Sqlite: Migrating Never Ends
A row in the table `__EFMigrationsLock` stayed behind, because the process was stopped while it was migrating (see [Migrations lock](../src/Infrastructure.Data.Sqlite/README.md#migrations-lock)). Check that nothing else is migrating the database, and then delete the row with any Sqlite tool:

```sql
DELETE FROM "__EFMigrationsLock";
```

A local database can also simply be deleted.

## Reverting Migrations From A Database
**This deletes everything that was saved in the tables and columns of the migrations.** For a deployed database use the `DbUpdater` with [`--target-migration`](../src/Infrastructure.Tools.DbUpdater/README.md#going-back-to-an-earlier-migration), which checks more, and follow the [steps for undoing a release](maintenance.md#steps-for-undoing-a-release). For a local one:

```powershell
# Sqlite
# revert to <prior-migration-name>
dotnet ef database update <prior-migration-name> --no-build --context ApplicationDbContext --connection "Data Source=./desic.db;" --project ./src/Infrastructure.Data.Sqlite
# revert to beginning (0)
dotnet ef database update 0 --no-build --context ApplicationDbContext --connection "Data Source=./desic.db;" --project ./src/Infrastructure.Data.Sqlite

# SqlServer
# revert to <prior-migration-name>
dotnet ef database update <prior-migration-name> --no-build --context ApplicationDbContext --connection "Server=(localdb)\MSSQLLocalDB;Database=Desic;Trusted_Connection=True;" --project ./src/Infrastructure.Data.SqlServer
# revert to beginning (0)
dotnet ef database update 0 --no-build --context ApplicationDbContext --connection "Server=(localdb)\MSSQLLocalDB;Database=Desic;Trusted_Connection=True;" --project ./src/Infrastructure.Data.SqlServer
```
