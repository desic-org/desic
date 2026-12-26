# Database Updater
This application can be used to initialize a database and/or apply migrations/seed data to it. It is designed to be run from the command line and can be used in conjunction with a CI/CD pipeline to automate database updates.

It works in every mode of the system, also while the system is read-only or down, since that is when it is usually needed. It never changes the mode.

## Database Initialization
This is the process of creating a new database and/or performing any initial configuration to it such as creating schemas, roles, and users (see [sqlserver.appsettings.json](../Infrastructure.Data.SqlServer/sqlserver.appsettings.json)). This is typically done when setting up a new environment for the first time. Note that this may (and currently does) include creating a migrations database user specifically for applying migrations to it. So this step, if performed, occurs before applying any migrations.

## Migrations
This is the process of applying changes to an existing database. Migrations are typically used to evolve the database over time as the application requirements change. This can include things such as adding/modifying/removing tables, columns, indexes, and constraints.

## Seeding
This is the process of inserting/updating/deleting specific data in the database that likely needs to be present for the application to function correctly (or in some cases facilitate testing).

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
| `--connection-init <CONNECTION>` | `-ci`  | The **exact** connection string for database initialization. The word `migrations` (case-sensitive) can be used for `<CONNECTION>` to use the same connection string as migrations (i.e. `-c`). No alterations to this connection string will be performed. If initialization is enabled and this is not provided, the connection string will be created from configuration with potential alterations such as substituting a userid or password. |
| `--connection <CONNECTION>` | `-c` | The **exact** connection string for applying migrations. No alterations to this connection string will be performed. If migrations are enabled and this is not provided, the connection string will be read from configuration for the selected provider: `ConnectionStrings:Sqlite` as is for `Sqlite`, or created from configuration with potential alterations such as substituting a userid or password for `SqlServer`. |
| `--provider <PROVIDER>` | `-p` | The database provider to use. Currently only 2 values are supported `Sqlite` and `SqlServer`. If not set, the `DbProvider` configuration element will be used. |
