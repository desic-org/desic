# Database Updater
This application can be used to initialize a database and/or apply migrations/seed data to it. It is designed to be run from the command line and can be used in conjunction with a CI/CD pipeline to automate database updates.

One run does these parts, in this order:

| Part | When |
| ---- | ---- |
| [Initialize](#database-initialization) (only SQL Server) | the connection string of the administrator is given |
| [Migrate](#migrations) | `Databases:Application:Migrations:Enabled` (`true` by default) |
| [Seed](#seeding) | `Databases:Application:Seeding:Enabled` (`true` by default) |

The exit code is 0 when everything is done, and otherwise 1, also when the process was asked to stop (e.g. by `docker stop`). The log says why. A run that failed or was stopped can simply be started again.

It works in every mode of the system, also while the system is read-only or down, since that is when it is usually needed. It never changes the mode.

## Connections
For `Sqlite` there is only `ConnectionStrings:Sqlite`. For `SqlServer`:

| Setting | For |
| ------- | --- |
| `ConnectionStrings:SqlServer` | migrating and seeding, as the user `migrations`. It also has the name of the database (`Database`). |
| `ConnectionStrings:SqlServerInitialization` | initializing, as an administrator of the server. Optional: without it the database and its users must already exist. It must have the same server, and needs no database. |
| `Databases:Application:SqlServer:Api:Password` | the password that the user `api` gets, which the [Api](../Api/README.md) signs in with |
| `Databases:Application:SqlServer:Migrations:Password` | the password of the user `migrations` |
| `Databases:Application:SqlServer:Initialization:Password` | the password of the administrator |

A connection string is used as it is. Only when it has a `User ID` and no password, the password of the setting for that user is added. So a password can be in either one, and a connection string that signs in in another way (e.g. `Integrated Security=true` or a managed identity) needs none.

Pass passwords as environment variables, because others on the same computer can see the arguments of a process. No password is ever logged, not even after an error. For example in production:

```powershell
docker run --rm `
  -e ConnectionStrings__SqlServer="Server=db.example.com;Database=Desic;User ID=migrations" `
  -e ConnectionStrings__SqlServerInitialization="Server=db.example.com;User ID=sa" `
  -e Databases__Application__SqlServer__Api__Password `
  -e Databases__Application__SqlServer__Migrations__Password `
  -e Databases__Application__SqlServer__Initialization__Password `
  <image>
```

An environment variable without a value here is copied from the one with the same name. Once the database exists, leave out the two of the administrator.

In development the connection strings are in [appsettings.Development.json](appsettings.Development.json), for LocalDB, and the passwords in the [user secrets](../../development.md#secrets).

## Database Initialization
This is the process of creating a new database and/or performing any initial configuration to it such as creating schemas, roles, and users (see [sqlserver.appsettings.json](../Infrastructure.Data.SqlServer/sqlserver.appsettings.json)). This is typically done when setting up a new environment for the first time. Note that this may (and currently does) include creating a migrations database user specifically for applying migrations to it. So this step, if performed, occurs before applying any migrations.

## Migrations
This is the process of applying changes to an existing database. Migrations are typically used to evolve the database over time as the application requirements change. This can include things such as adding/modifying/removing tables, columns, indexes, and constraints. The log has the name of each migration that was applied.

### Database of another version
Nothing is migrated or seeded when the database has a migration that this version doesn't know, because it would remove reference data that only the other version knows:

- **The database is newer:** it also has every migration that this version knows. The log has a warning, and the exit code is 0, so an older version of the application can still be deployed.
- **The database is different:** it also lacks a migration that this version knows, e.g. a local database after the migration `Initial` was created again. This is an error. Delete the database if it is only a local one.

## Seeding
This is the process of inserting/updating/deleting specific data in the database that likely needs to be present for the application to function correctly (or in some cases facilitate testing).

Every run compares the reference data to the one of this version: it adds what is missing, corrects what is different, and removes what no longer exists. `Databases:Application:Seeding:Method` decides this, and is `Full` in [appsettings.json](appsettings.json). With `Fast` a table that already has records is skipped.

An older version with the same migrations therefore puts back its own reference data, e.g. an older list of time zones. The next run of the newer version corrects that.

When an entity type is removed from the code while records still refer to it, seeding fails with an error of the database. A migration has to remove or change those records first.

When seeding fails, everything that it changed is undone, except the entity types and labels. The table `Processes` then has a record with the date and the error (`FailedOn` and `Message`). Only one run can seed a database at a time, and another one waits for it.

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

Optionally, `AdditionalLogins` (a list of `Issuer` and `Subject`) links more logins to the same user. They are only added when this creates the user, and the update fails if one of them belongs to another user. In development the AppHost uses this for [Keycloak](../../development.md#keycloak).

## Command line arguments
| Option | Short | Description |
| ------ | ----- | ----------- |
| `--connection <CONNECTION>` | `-c` | Replaces `ConnectionStrings:Sqlite` or `ConnectionStrings:SqlServer`. The connection string of the administrator in the settings is then ignored, because it could be for another server. |
| `--connection-init <CONNECTION>` | `-ci`  | Replaces `ConnectionStrings:SqlServerInitialization`. To sign in as the same user for everything, give the same connection string twice. |
| `--provider <PROVIDER>` | `-p` | The database provider to use. Currently only 2 values are supported `Sqlite` and `SqlServer`. If not set, the `DbProvider` configuration element will be used. |

Any other setting can also be an argument, e.g. `--Databases:Application:Seeding:Enabled false`.
