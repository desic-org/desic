---
paths:
  - "src/Application/**/*.cs"
  - "src/Domain/**/*.cs"
  - "src/Infrastructure*/**/*.cs"
  - "src/Api/Controllers/**/*.cs"
  - "test/{Application,Domain,Infrastructure}*/**/*.cs"
---

# Saving Changes

## Who and When

- `AuditingInterceptor` fills in the created and modified values (`*By*`, `*On`) on save, with `ICurrentActor` (the calling user in the Api, the label "System" elsewhere or without a user) and the injected `TimeProvider`. Use cases don't set them.
- Values that are set explicitly are kept: for a new record while `*On` isn't the default, for a changed one when `ModifiedOn` was changed. Seeding records its own process this way.
- `DbSet.Remove` of an `ISoftDeletable` entity becomes a soft delete, with its deleted values filled in. Queries still find the record, unless they leave it out themselves (`WhereNotDeleted()`).
- **`ExecuteUpdate` and `ExecuteDelete` skip the interceptors**: no audit values, `ExecuteDelete` really deletes, the version stays the same (so change it yourself), and the mode of the system isn't checked. `UncheckedChangesTests` has the list of every use: read its comment before adding one.

## Dates

- Get the current time from `TimeProvider`, not from `DateTime.UtcNow`. The `EntityExtensions.Set*By` methods of Domain get `on` as a parameter.
- Every date with a time (`DateTime`) is in UTC in the database and the api. Only the frontend converts it, to the time zone of the user.
- Saving a `DateTime` that isn't marked as UTC, or comparing a column to one, throws (`SetUtcValueConverterForAllDateTimeProperties`).
- Dates without a time (`DateOnly`) are never converted.
- See "Dates" in `docs/new-entity.md`, also for an endpoint that accepts a date and for future appointments.

## Ids

- Create an id with `_dbContext.CreateSequentialGuid()`, never with `Guid.NewGuid()`.

## Versions

- Entities that can be edited implement `IVersioned` (now `User`, `Role` and `Person`). `Version` is a concurrency token and gets a new value on every save from `AuditingInterceptor`, because Sqlite has no `rowversion`.
- The version of a `Role` also covers its permissions, and that of a `Person` its email addresses and phone numbers: the interceptor refuses to save an `IRoleDetail` or `IPersonDetail` without a change to its role or person.
- `Users/Update/` is the example: load with `AsTracking()`, compare the `Version` of the request, save, and turn a `DbUpdateConcurrencyException` into a `VersionMismatchError` (412).
- Updates are `PUT` with all values that can be edited, no `PATCH`. Values with their own rules (e.g. disabling a user) get their own endpoint.
- Changes that don't depend on the other values (disabling, enabling and deleting a user, deleting a role or a person) don't need `If-Match`, and return a 409 if the record was changed at the same moment (e.g. `UserErrors.ChangedConcurrently`).
- Adding or removing a single permission of a role doesn't need it either, but gives the role a new version, so it tries again first (`RolePermissionChanges`). Changing several permissions of a role needs the version of the role.
- The access of a user has no record of its own, so its version is calculated (`UserAccessQueries`) and compared before the save, not by it. The use case that changes several roles and permissions at once needs it in `If-Match`. It first starts a transaction that only one at a time can have for that user (`BeginExclusiveTransactionAsync`), and reads everything after that. Don't use the version of the user for this: people who may not see access get that one too.
- Disabled users keep their login, roles and permissions for when they are enabled again. Deleting a user is permanent: there is no restore, and their username and login stay reserved.
