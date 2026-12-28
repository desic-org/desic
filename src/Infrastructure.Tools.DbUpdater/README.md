# Database Updater
This application can be used to initialize a database and/or apply migrations/seed data to it. It is designed to be run from the command line and can be used in conjunction with a CI/CD pipeline to automate database updates.

One run does these parts, in this order:

| Part | When |
| ---- | ---- |
| [Initialize](#database-initialization) (only SQL Server) | the connection string of the administrator is given |
| [Migrate](#migrations) | `Databases:Application:Migrations:Enabled` (`true` by default) |
| [Give the api access](#access) (only SQL Server) | after every time that it migrates |
| [Seed](#seeding) | `Databases:Application:Seeding:Enabled` (`true` by default) |

The exit code is 0 when everything is done, and otherwise 1, also when the process was asked to stop (e.g. by `docker stop`). The log says why. A run that failed or was stopped can simply be started again. Only with Sqlite the next run can keep waiting, when the previous one was stopped while migrating: see [Migrating Never Ends](../../docs/migrations.md#sqlite-migrating-never-ends).

It works in every mode of the system, also while the system is read-only or down, since that is when it is usually needed. It never changes the mode.

## Connections
For `Sqlite` there is only `ConnectionStrings:Sqlite`. For `SqlServer`:

| Setting | For |
| ------- | --- |
| `ConnectionStrings:SqlServer` | migrating and seeding, as the user `migrations`. It also has the name of the database (`Database`). |
| `ConnectionStrings:SqlServerInitialization` | initializing, as an administrator of the server. Optional: without it the database and the user `migrations` must already exist. It must have the same server, and needs no database. |
| `Databases:Application:SqlServer:Api:Password` | the password that the user `api` gets, which the [Api](../Api/README.md) signs in with |
| `Databases:Application:SqlServer:Migrations:Password` | the password of the user `migrations` |
| `Databases:Application:SqlServer:Initialization:Password` | the password of the administrator |
| `Databases:Application:SqlServer:Initialization:Contained` | whether a new database is [contained](#users) (`true` by default) |
| `Databases:Application:SqlServer:Api:UserId` | the name of the user `api`, when it needs another one |

A connection string is used as it is. Only when it has a `User ID` and no password, the password of the setting for that user is added. So a password can be in either one, and a connection string that signs in in another way (e.g. `Integrated Security=true` or a managed identity) needs none.

Pass passwords as environment variables, because others on the same computer can see the arguments of a process. No password of SQL Server is ever logged, not even after an error. For example in production:

```powershell
docker run --rm `
  -e ConnectionStrings__SqlServer="Server=db.example.com;Database=Desic;User ID=migrations" `
  -e ConnectionStrings__SqlServerInitialization="Server=db.example.com;User ID=sa" `
  -e Databases__Application__SqlServer__Api__Password `
  -e Databases__Application__SqlServer__Migrations__Password `
  -e Databases__Application__SqlServer__Initialization__Password `
  <image>
```

An environment variable without a value here is copied from the one with the same name. Once the database exists, leave out the two of the administrator: they are only needed again to repair the user `migrations`, or for new passwords when the database isn't [contained](#users).

In development the connection strings are in [appsettings.Development.json](appsettings.Development.json), for LocalDB, and the passwords in the [user secrets](../../docs/development.md#secrets).

## Database Initialization
As the administrator of the server, this creates the database if it doesn't exist, and the user `migrations`, who does everything else. If that user exists with another password, it gets the one of the settings, and it is made the owner (`db_owner`) again when it no longer is. In a database that isn't [contained](#users) the administrator also creates `api` or changes its password, and connects both users to their logins again when they no longer are, e.g. after restoring a backup of another server. Nothing else in an existing database changes, so this can run every time.

When `migrations` signs in in another way than with a password, or is an administrator of the server, it is never created or changed.

### Users
| User | Can |
| ---- | --- |
| `api` | read and change everything in the schema `app`, and only read the schema `ref` |
| `migrations` | everything in the database (`db_owner`), and nothing else on the server |
| the administrator | everything on the server |

There are two kinds of databases. `Databases:Application:SqlServer:Initialization:Contained` chooses the one of a new database. An existing one stays what it is.

- **Contained** (`true`, the default): the users and their passwords are in the database itself, so `migrations` can also create `api` and change its password. The server has to allow this (`contained database authentication`), so the administrator turns that on.
- **Not contained** (`false`): each user belongs to a login of the server with the same name. Only the administrator can create these and change their passwords. A login belongs to the whole server: when several databases on it use this tool, give their users other names, otherwise they share their passwords. After restoring a backup on another server, a run with the administrator connects the users to their logins again.

### Azure SQL Database
> This wasn't tried on a real Azure SQL Database yet, only with an administrator who has no rights outside of the database.

The tool never creates a database in Azure, because that costs money and needs choices. Create it first, then run the tool with the administrator of the server:

```
ConnectionStrings__SqlServer=Server=tcp:<server>.database.windows.net,1433;Database=Desic;User ID=migrations;Encrypt=True
ConnectionStrings__SqlServerInitialization=Server=tcp:<server>.database.windows.net,1433;User ID=<administrator>;Encrypt=True
```

The passwords are the same settings as above. A database that is paused gets the time to start.

### When the tool may not use an administrator
Someone else then has to create the database and `migrations` once. In a contained database, or in Azure:

```sql
CREATE USER [migrations] WITH PASSWORD = '...';
ALTER ROLE [db_owner] ADD MEMBER [migrations];
```

Otherwise, with the logins in `master` and the users in the database:

```sql
CREATE LOGIN [migrations] WITH PASSWORD = '...';
CREATE LOGIN [api] WITH PASSWORD = '...';
USE [Desic];
CREATE USER [migrations] FOR LOGIN [migrations];
CREATE USER [api] FOR LOGIN [api];
ALTER ROLE [db_owner] ADD MEMBER [migrations];
```

## Migrations
This is the process of applying changes to an existing database. Migrations are typically used to evolve the database over time as the application requirements change. This can include things such as adding/modifying/removing tables, columns, indexes, and constraints. The log has the name of each migration that was applied.

### Database of another version
Nothing is migrated or seeded when the database has a migration that this version doesn't know, because it would remove reference data that only the other version knows:

- **The database is newer:** it also has every migration that this version knows. The log has a warning, and the exit code is 0, so an older version of the application can still be deployed.
- **The database is different:** it also lacks a migration that this version knows, e.g. a local database after the migration `Initial` was created again. This is an error. Delete the database if it is only a local one.

### Going back to an earlier migration
With `--target-migration` the tool only undoes every migration after the given one, for example because a release turned out to be wrong:

```powershell
dotnet Desic.Infrastructure.Tools.DbUpdater.dll --target-migration <name or id of a migration, or 0 to undo all of them>
```

**This deletes everything that was saved in the tables and columns of those migrations**, so make a backup first. The log has a warning with the migrations that it undoes. The steps for a release are in the [README of the Api](../../docs/maintenance.md#steps-for-undoing-a-release).

- Use the version of the tool that added the migrations: an older one doesn't know how to undo them, and gives an error.
- It never goes forward: a migration that the database doesn't have is an error.
- It does nothing else: the database isn't initialized or seeded, and passwords stay as they are.
- The next normal run of the same version applies the migrations again.
- It has to be an argument. As a setting or environment variable it does nothing, because one that stays behind would undo the next migration at every deployment.

## Access
After migrating, `migrations` gives `api` its permissions, through the role `rl_api`. They are in the code ([ApplicationDatabaseInitializer](../Infrastructure.Data.SqlServer/ApplicationDatabaseInitializer.cs)), so a new one reaches every database with the next run. To take one away, also add a `REVOKE` there.

`api` only gets another password when it can't sign in with the one of the settings, because that also stops its open connections. At the end the tool checks that `api` can sign in, and otherwise fails. When someone gave `api` more rights than it needs, e.g. another role, it keeps them, and the log has a warning. Without `Databases:Application:SqlServer:Api:Password` the user `api` has to exist, and the log has a warning that this wasn't checked.

## Seeding
This is the process of inserting/updating/deleting specific data in the database that likely needs to be present for the application to function correctly (or in some cases facilitate testing).

Every run compares the reference data to the one of this version: it adds what is missing, corrects what is different, and removes what no longer exists (countries and time zones are soft deleted, and labels are never removed). `Databases:Application:Seeding:Method` decides this, and is `Full` in [appsettings.json](appsettings.json). With `Fast` a table that already has records is skipped. The system roles don't depend on it: every run adds missing ones and restores deleted ones.

An older version with the same migrations therefore puts back its own reference data, e.g. an older list of time zones. The next run of the newer version corrects that.

When an entity type is removed from the code while records still refer to it, seeding fails with an error of the database. A migration has to remove or change those records first.

When seeding fails, everything that it changed is undone, except the entity types and labels. The table `Processes` then has a record with the date and the error (`FailedOn` and `Message`). Only when the entity types or labels of a new database can't be added there is no such record, so look at the log. Only one run can seed a database at a time, and another one waits for it.

To only seed, turn off migrating, and don't give the connection string of the administrator. The database must already have all migrations of this version, otherwise it is an error:

```powershell
dotnet Desic.Infrastructure.Tools.DbUpdater.dll --Databases:Application:Migrations:Enabled false
```

### First administrator
Permissions are given by administrators, so the first one has to come from configuration: the issuer and subject of their login (as in its access token), and a username.

```json
"Databases": {
  "Application": {
    "Seeding": {
      "Administrator": {
        "Issuer": "https://login.example.com/",
        "Subject": "the-login's-subject",
        "Username": "first-admin"
      }
    }
  }
}
```

This is only applied while there is no administrator who can sign in, so it never restores one that was removed on purpose, but can be used to recover if all of them are lost. If the login is already registered, its user becomes the administrator and keeps its username. The update fails if the login belongs to a disabled or deleted user, or if the username belongs to a user with a different login. Incomplete or invalid values always fail the update, even if there already is an administrator. The subject is the value of the claim the api reads (`Authentication:SubjectClaimType`, e.g. `oid` for Entra).

Optionally, `AdditionalLogins` (a list of `Issuer` and `Subject`) links more logins to the same user. They are only added when this creates the user, and the update fails if one of them belongs to another user. In development the AppHost uses this for [Keycloak](../../docs/development.md#keycloak).

## Command line arguments
| Option | Short | Description |
| ------ | ----- | ----------- |
| `--connection <CONNECTION>` | `-c` | Replaces `ConnectionStrings:Sqlite` or `ConnectionStrings:SqlServer`. The connection string of the administrator in the settings is then ignored, because it could be for another server. |
| `--connection-init <CONNECTION>` | `-ci`  | Replaces `ConnectionStrings:SqlServerInitialization`. To sign in as the same user for everything, give the same connection string twice. |
| `--target-migration <MIGRATION>` | `-t` | Only [goes back to an earlier migration](#going-back-to-an-earlier-migration), which deletes data. |
| `--provider <PROVIDER>` | `-p` | The database provider to use (`--DbProvider` is the same). Currently only 2 values are supported `Sqlite` and `SqlServer`. If not set, the `DbProvider` configuration element will be used. |

Any other setting can also be an argument, e.g. `--Databases:Application:Seeding:Enabled false`. A name without a colon that isn't in this table is an error. A misspelled setting with a colon isn't noticed, so look at the first lines of the log: they say what the run does.
