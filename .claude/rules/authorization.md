---
paths:
  - "src/Api/**/*.cs"
  - "src/Application/**/*.cs"
  - "src/Domain/{Authorization,Roles,RolePermissions,UserRoles,UserPermissions}/**/*.cs"
  - "src/Infrastructure/Data/{Roles,UserRoles}/**/*.cs"
  - "test/{Api,Application,Domain}.Tests.*/**/*.cs"
---

# Authorization

What each permission allows is in `docs/users-and-permissions.md`.

## Permissions

- Permissions are string constants in `Domain/Authorization/Permissions.cs`. Also add a new one to `Descriptions`, with a short text for the people who give it. Never rename or reuse a value.
- **Only a permission to look at something may have an action that starts with `read`**: while the system is read-only the frontend only keeps those, and `system.manage-mode`.
- Users get them from roles (`UserRole` → `Role` → `RolePermission`) and directly (`UserPermission`). They only add up, there are no denials.
- Seeing the access of users (`users.read-access`, also for anything else that shows who has which role) and changing it (`users.manage-access`) are two permissions, and neither includes the other. Every registered user can see their own access (`GET /v1/me/access`).

## Endpoints

- Endpoints check permissions, never roles.
- Every endpoint states who can call it in exactly one way (`Api/Common/AccessAttributes.cs`): `[RequirePermission(Permissions.X.Y)]`, `[AnyRegisteredUser]`, the `ValidTokenPolicy`, or `AllowAnonymous`. `EndpointAccessTests` fails otherwise.
- Registration is open, so `[AnyRegisteredUser]` means almost anyone.
- Add new endpoints to the functional `PermissionTests`, with a row for each permission. It fails when one of a `[RequirePermission]` is missing, but doesn't notice one that only the use case checks (e.g. for `Deleted`).

## Checks in Use Cases

- `GetCurrentUserRequest` loads the permissions for every request (not cached). All checks go through `CurrentUser.HasPermission`.
- A use case that needs the caller gets `CurrentUser` in its request. A failed check returns a `PermissionRequiredError` (403). Rules that depend on the record belong in the handler.
- Contact values (`EmailAddress`, `PhoneNumber`) never identify a login, link accounts or grant anything. Anything that matters for security only uses rows with `IsVerified`. They stay when their person is deleted, so a query that only reads contact values, also verified ones, has to check that the person isn't deleted.

## Administrators

- The system role `Administrator` has every permission in code, without `RolePermission` records, and can't be changed or deleted. `CurrentUser.IsAdministrator` is only for rules about administrators themselves.
- Only administrators can add or remove administrators, and only they can change a user who is one (`AdministratorRules.CheckCanChangeUserAsync`).
- The last administrator who can sign in (`QueryAdministratorUserIds`) can't be removed (`UserAccessChanges.CheckNotTakenFromLastAdministratorAsync`), disabled or deleted (`AdministratorRules.CheckNotLastAdministratorAsync`).
- The first administrator comes from the configuration (`Databases:Application:Seeding:Administrator`), and `AdministratorSeeder` applies it while no administrator can sign in. In development that is the default login of `create-dev-token.ps1`, plus `developer` of Keycloak (`AdditionalLogins`). Seed it after the test data, because the fast method skips the test users once any user exists.

## Giving and Taking Access

- **Nobody can give what they don't have** (`PermissionGrants`): a direct permission, a permission of a role, or a role.
- For the same reason only someone who has all permissions of a role can rename it (`CheckCanRenameRole`): people choose a role by its name, so exchanging two names could make others give more than they think.
- The rules for changing the access of a user are only in `UserAccessChanges` and `PermissionGrants`, for one change and for several at once (`Users/Access/Change/`).
- Check what the caller may do before leaving out what the user already has or doesn't have. Otherwise the answer tells that to someone who may not see it.
- A request with a body that gives access (`Users/Access/Change/`, `Roles/ChangePermissions/`, and creating a role with permissions) first calls `ReadAgainAsync` (`GrantedPermissionsQueries`) and only uses its result: the current user is loaded before the body is read, and someone can send a body slowly.

## Deleted Records

- **Every query says for each table with soft delete that it names what to do with deleted records**, directly after the table (`SoftDeleteQueries.cs`): `WhereNotDeleted()`, `WithDeleted(...)` or `IncludingDeletedUnchecked()`. There are no global query filters.
- `SoftDeleteChoiceInterceptor` refuses a query without a choice when it runs, also in production. It doesn't know whether the choice is the right one, and doesn't see a table that is only reached through a navigation property, or that is in the text of `FromSql`, `SqlQuery` or a command on the connection. It wants `DeletedOn == null` as a condition of its own, and refuses `Find`, `Reload` and `GetDatabaseValues`.
- `SoftDeleteRelationsTests` lists for every relation whether parent and child are always deleted together. If not, a query that reads the parent through a navigation property needs its own `DeletedOn == null`, and one that reads only the children has to check the parent too. A query that decides access always checks every table, with written joins.
- Roles and grants are soft deleted, so the records are also the history. **A soft deleted record must never grant access**: a query that decides access joins every table that matters (e.g. `Roles`, to leave out deleted roles) with `WhereNotDeleted()`, and never uses `IncludingDeletedUnchecked`, unless it refuses deleted records itself (like the one that finds the current user).
- In a left join `WhereNotDeleted()` belongs on the joined table, not in the `where` at the end. Otherwise the records without a match disappear, e.g. the administrator role, which has no permission records.
- Use cases return deleted items only through `WithDeleted` (`DeletedItemsQueries.cs`), which checks the `...ReadDeleted` permission and logs who asked. The contact details of a person aren't deleted with the person, so `GetPersonByIdRequestHandler` reads them in their own query after it found the person.
- Other tables in the query of `WithDeleted` need their own choice. Only use `IncludingDeletedUnchecked` there for a record that can't be deleted without the item (the person of a user, and the other way around). Don't use it for what can also be removed earlier (e.g. the roles of a user), otherwise removed ones show up.
- `DeletedItemsQueriesTests` has a list of every use of `WithDeleted` and `IncludingDeletedUnchecked`. Check what its comment says before adding one.
