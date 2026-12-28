# API Project

## Dependency Chain

| Project(s)                    |
|-------------------------------|
| Api                           |
| Infrastructure.Data.Providers |
| Infrastructure                |
| Application                   |
| Domain                        |

All of the above can have direct and/or indirect references to:

| Project                   |
|---------------------------|
| Shared                    |

The Api also references ServiceDefaults (telemetry, health checks, resilience), which it shares with the [BFF](../Bff/README.md).

This API is designed not to have any dependencies on a specific entity framework provider project (e.g. Infrastructure.Data.SqlServer). Those are currently only used by the database updater and test projects to apply migrations to a database and/or create it. The `DbProvider` configuration element can be used to control the desired provider.

## OpenAPI Document

The OpenAPI document describes the API for developers of other systems, who don't know this code. It is in three places:

- [src/web/openapi.json](../web/openapi.json), in source control. The types of the frontend are generated from it, and a test fails when it isn't the same as what the API generates.
- The download `openapi` of the workflow, for people who don't use the repository. The workflow only stores it when it ran the tests.
- `/openapi/v1.json` of the API itself, and Swagger UI at `/swagger`, only in development.

Everyone who gets the document can read all permissions and rules in it. So for an API that isn't public, decide who can get it. The rules for its texts are in [new-entity.md](../../new-entity.md#openapi-texts).

## Authentication

Access tokens (JWT) are issued by an external identity provider (e.g. Entra, Okta, Auth0, Keycloak) and only validated by this API. Every endpoint requires a valid token of a registered user, and most also a permission (see below). The exceptions are registering itself, which only requires a valid token, and endpoints that explicitly allow anonymous access (e.g. the health checks). The provider is configured under `Authentication:Schemes:Bearer`, and outside of development the API will not start without it:

| Setting         | Value                                                                                                    |
|-----------------|----------------------------------------------------------------------------------------------------------|
| `Authority`     | base URL of the identity provider, used to retrieve its issuer name and signing keys                     |
| `ValidAudience` | identifier of this API at the identity provider, so tokens issued for other applications are not accepted |

For example as environment variables: `Authentication__Schemes__Bearer__Authority` and `Authentication__Schemes__Bearer__ValidAudience`. See [development.md](../../development.md#access-tokens) for creating tokens during development.

### Users

A login at the identity provider is linked to a user by the token's issuer and subject (the `UserIdentity` entity). Anyone with a valid token can register once using `POST /v1/me` with a username, which creates the user and the link. It can also send the `locale` and `timeZone` of the browser, which are used where the token has none (see Profile Claims). The login of a disabled or deleted user stays linked, so it can't be used to register again. `GET /v1/me` returns the calling user with their permissions, the locale and time zone of their person, which the client uses to show dates, and how they want to see the frontend (see [Own Details](#own-details)).

Requests with a valid token but without access get a 403 response with one of these problem `type` values:

| Type                                   | Meaning                                                         |
|----------------------------------------|-----------------------------------------------------------------|
| `urn:problem-type:user-not-registered` | no user is linked to the login, the client can offer to register |
| `urn:problem-type:user-not-active`     | the linked user is disabled or deleted                          |
| `urn:problem-type:permission-required` | the user does not have a permission that is needed, or only an administrator can do this; `detail` says more |

A 403 with another `type` means that the token doesn't say who the user is, e.g. because the subject claim is missing.

The general text of the OpenAPI document ([OpenApiGeneralInformation](Common/OpenApiGeneralInformation.cs)) explains the same types to callers, so change both. A 404 of an entity type, label, process, user, person, role or permission and every 409 also have their own type for each reason, which are only listed there and in [ProblemTypes](Common/ProblemTypes.cs).

#### Changing Users

| Request                              | Permission      | Effect                                                                                                           |
|--------------------------------------|-----------------|------------------------------------------------------------------------------------------------------------------|
| `PUT /v1/users/{id}`                 | `users.update`  | changes the username, see [below](#preventing-lost-updates) for the required `If-Match` header                   |
| `PUT /v1/users/{id}/disabled`        | `users.disable` | disables the user, who keeps their login, roles and permissions for when they are enabled again                  |
| `DELETE /v1/users/{id}/disabled`     | `users.disable` | enables the user again                                                                                           |
| `DELETE /v1/users/{id}`              | `users.delete`  | deletes the user, their person and its contact details: they can't be restored, and their username and login can't be used for another user. The records are kept, and can be read with a permission (see [Deleted Items](#deleted-items)) |

Disabling and deleting take effect with the user's next request. Only administrators can make these changes to an administrator.

#### Own Details

Every registered user, without any permission, can see their own access, read and change their own person (see People), and choose how they see the frontend:

| Request                           | Effect                                                                                                 |
|-----------------------------------|--------------------------------------------------------------------------------------------------------|
| `GET /v1/me/access`               | the caller's own username, roles and permissions, as in `GET /v1/users/{id}/access` (see Permissions)  |
| `GET /v1/me/person`               | the person with its email addresses and phone numbers, and an `ETag`                                    |
| `PUT /v1/me/person`               | the same as `PUT /v1/people/{id}` for the caller's own person                                           |
| `PUT /v1/me/person/contact-details` | the same as `PUT /v1/people/{id}/contact-details` for the caller's own person                         |
| `PUT /v1/me/preferences/appearance` | saves the theme and the main color, both are required                                                  |
| `PUT /v1/me/preferences/lists/{list}` | saves the page size and the columns of one list, e.g. `people`; it replaces everything that was saved for that list |
| `DELETE /v1/me/preferences`       | removes all of these choices, so that the defaults apply again                                          |

The access, the person and the preferences are always those of the caller's user (there is no id in the path). The rules for the person are those of the people endpoints: `If-Match` is required, the values that come from the identity provider can't be changed, a new locale or time zone must be in its list, and a body can't set a source, a verified flag or an id. A change of the values that come from the identity provider (a request with a token that has other values, or without a value that was there) changes the person's version, so a `PUT` with an `ETag` loaded before it gets a 412: load the person again.

The preferences have no request of their own to read them: `GET /v1/me` returns them (`preferences`), since the frontend needs them before it shows anything.

- They only contain what the user chose, because only the frontend knows the defaults. So someone who never chose anything has no records. For the columns of a list these are two lists: `addedColumns` are shown although they aren't by default, and `hiddenColumns` the other way around. A new column that is shown by default is then also there for someone who once hid another one.
- The API doesn't know which lists and columns exist. It only checks the notation of the name of a list (lowercase words with a hyphen between them), and the limits: a user can have preferences for 50 lists, each with 30 added and 30 hidden columns, a name has at most 50 characters, and a page size is 1 to 1000. The limits are there because anyone can register. Someone who does it on purpose can still store about 900,000 characters, and exceed the 50 lists by as many requests as they send at the same moment, which only makes their own `/v1/me` larger.
- They aren't part of the user or the person, so saving them doesn't change when those were modified, or their version. Nobody needs their history, so they have no created and modified values and are really deleted. The ones of a deleted user stay, as their roles do.

### Permissions

A newly registered user can only use `/v1/me` and the addresses below it, `/v1/iana-time-zones`, `/v1/cldr-locales` and `GET /v1/system-status`. Everything else needs a [permission](../Domain/Authorization/Permissions.cs), which users get from their roles or directly. The `Administrator` role has all of them, see the DbUpdater [readme](../Infrastructure.Tools.DbUpdater/README.md#first-administrator) for creating the first administrator. Permissions are looked up for every request, so changes apply immediately.

Roles and their permissions are managed with `/v1/roles`, and the roles and direct permissions of a user with `/v1/users/{id}/roles` and `/v1/users/{id}/permissions` (one at a time) or `POST /v1/users/{id}/access/changes` (several at once). `/v1/users/{id}/access` shows a user's username and where their permissions come from, and `/v1/permissions` lists what can be given, with a description of what each permission allows:

- Seeing the access of users and changing it are two permissions, and neither one includes the other: `users.read-access` is for `/v1/users/{id}/access` and the filters `Role` and `RoleId` of `/v1/users`, and `users.manage-access` for the requests that give or take away something. The frontend only shows someone's access with the first one, so there it takes both to change it, and also `roles.read` to add something. That isn't what protects access: with only `users.manage-access` someone can still change it with a request to the API, within the rules below. Only `POST /v1/users/{id}/access/changes` needs both, because it needs the `ETag` of the access.
- `POST /v1/users/{id}/access/changes` and `POST /v1/roles/{id}/permissions/changes` allow exactly what the requests for a single role or permission allow, and save everything or nothing. They have at most 100 items per list. A body can be sent slowly, so for these requests, and for creating a role with permissions, the API reads the access of the caller again after it: what was taken away from them in the meantime no longer counts.
- Someone who may change access, or rename users or roles, can keep doing that, so that every request with an `ETag` that involves it gets a 412. The log shows every change and who made it. If trying again doesn't help, first disable them: that needs no `ETag`.
- Everyone can see their own access with `GET /v1/me/access`: the names of their roles, and which permissions each of these has. So the name of a role isn't the place for a remark about the people who have it.
- Who is an administrator can also be found out without `users.read-access`: someone who may change, disable or delete users gets a different answer for an administrator.
- Nobody can give out a permission they don't have themselves, whether directly, by adding it to a role or by giving someone a role.
- `PUT /v1/roles/{id}` renames a role, see [below](#preventing-lost-updates) for the required `If-Match` header. It needs `roles.manage` and `roles.read`, because the response has the permissions of the role, and the caller needs to have all of these permissions as well. Otherwise someone could exchange the names of a harmless and a powerful role, so that others give out the powerful one by mistake. The old and the new name are in the log, with who changed it.
- Renaming only checks the permissions that a role has at that moment, and permissions can be taken away from a role without having them. So before giving a role more permissions, or back what it lost, check who has it, with the filter `RoleId` of `/v1/users`: its name can be the one that another role had before (the log says who renamed a role).
- A role can only be deleted while no user has it. When someone renames it or changes its permissions at the same moment, that is a 409 too: try again.
- `system.manage-mode` is for making the system read-only or taking it down. Someone who has it can keep the site closed for everyone, see [Maintenance](#maintenance).
- The `Administrator` role can't be renamed, changed or deleted. Only administrators can give it to someone or take it away, and the last administrator who can sign in can't be removed, disabled or deleted.

Every endpoint must state who can call it, normally with `[RequirePermission(...)]` (see [AccessAttributes.cs](Common/AccessAttributes.cs)). A test fails for endpoints that don't.

#### Deleted Items

Deleting a user, person or role keeps its record. The lists of users, people and roles, and the requests for a single one (e.g. `GET /v1/users/{id}`), have the option `Deleted` to return them:

| `Deleted`             | Returns                                                                              |
|-----------------------|--------------------------------------------------------------------------------------|
| `Exclude` or not sent | only items that aren't deleted, also for someone who may read deleted ones           |
| `Include`             | all items; the deleted ones have a `deleted` object that says when and by whom       |
| `Only`                | only deleted items                                                                   |

A single item that the option leaves out is a 404: a deleted one without the option, and one that isn't deleted with `Only`. `/v1/me` and `/v1/me/person` don't have the option.

A deleted person has the contact details that were deleted together with them, not the ones that were removed before (`people.read-contact-details` is still needed). A deleted role has the permissions that it had when it was deleted.

The lists can filter deleted items by when and by whom they were deleted (`DeletedOnMin`, `DeletedOnMax`, `DeletedById` and `DeletedByTypeKey`). These filters can only be used with `Include` or `Only`, otherwise they are a 400, and they only find deleted items, also with `Include`. The lists can also be ordered by `DeletedOn`. Items that aren't deleted have no such date: they come first, or last with the newest first (`Asc=false`).

`Include` and `Only` need a permission in addition to the one to read the items: `users.read-deleted`, `people.read-deleted` or `roles.read-deleted`. Without it the answer is a 403 (`urn:problem-type:permission-required`) that names it, whether or not there are deleted items, and the same for every id. Before giving someone one of these permissions:

- Administrators have them, like every permission. So they can see the names, contact details, locale and time zone of deleted people. Everyone else needs to be given them.
- They are for everything that was ever deleted, because the records are never erased. `people.read-deleted` shows the names, locale and time zone of all deleted people, and also their contact details to someone who has `people.read-contact-details`.
- Related values are shown as for items that aren't deleted. `users.read-deleted` alone shows the `displayName` and `personId` of a deleted user, and `people.read-deleted` alone the `userId` of a deleted person, which tells that this user was deleted too.
- A deleted item can only be read. It can't be changed, deleted again or given to anyone (a role): that is a 404, as if it doesn't exist (or a 400 for a role in `POST /v1/users/{id}/access/changes`). A deleted user or role still grants nothing.

Every valid request with `Include` or `Only` from someone who may read the items is logged with the id of that user, and for a single item also its id, also when it is refused because of this permission. This line has no names or filters, so for a list it doesn't say which items were asked for or returned.

### Items That Are Only To Look At

The api can't add or change these items. The records of countries, processes and labels say when and by whom they were created and last modified, those of entity types don't.

| Permission          | Allows                                                                                                                   |
|---------------------|--------------------------------------------------------------------------------------------------------------------------|
| `countries.read`    | `GET /v1/iso3166-countries`                                                                                              |
| `entity-types.read` | `GET /v1/entity-types` and `GET /v1/entity-types/{id}`                                                                   |
| `labels.read`       | `GET /v1/labels` and `GET /v1/labels/{id}`: names that can be shown as who did something when it wasn't a user, e.g. "System" |
| `processes.read`    | `GET /v1/processes` and `GET /v1/processes/{id}`: what the system did by itself, e.g. filling the database, with the error of one that failed |

Someone without the permission still sees the name of a label or process in the `by` of other items, only not the label or process itself.

The `message` of a process that failed is the text of the error that stopped it, at most 250 characters. It can contain names of tables, servers or files, or a value that was being saved. When the first administrator can't be created, it can contain their username, or the login (issuer and subject) that is already in use. So be careful to whom you give `processes.read`. The status `Started` can also be a process that crashed, because then nothing records its end.

### People

A person holds the personal values of a user (names, locale, time zone, email addresses and phone numbers). Every user has one person, and a person can exist without a user. Permissions:

| Permission                    | Allows                                                                                                       |
|-------------------------------|--------------------------------------------------------------------------------------------------------------|
| `people.read`                 | `GET /v1/people` and `GET /v1/people/{id}`: names, locale and time zone                                       |
| `people.read-contact-details` | the email addresses and phone numbers in `GET /v1/people/{id}`; for changing them also `people.update` is needed |
| `people.read-deleted`         | also deleted people in `GET /v1/people` and `GET /v1/people/{id}`, in addition to `people.read` (see [Deleted Items](#deleted-items)) |
| `people.create`               | `POST /v1/people`                                                                                             |
| `people.update`               | `PUT /v1/people/{id}` and `PUT /v1/people/{id}/contact-details`                                               |
| `people.delete`               | `DELETE /v1/people/{id}`                                                                                      |

Without `people.read-contact-details` the response has no `emailAddresses` and `phoneNumbers` at all (they are not empty lists); a person's own details are the exception. A deleted person only has the ones that were deleted together with them. Everyone with `people.read` also sees when, and by whom, a person (including its contact details) was last changed, and the `userId` of the user the person belongs to. `/v1/users` shows a user's `personId` and `displayName` only, never contact details.

Contact values never identify a login, link accounts or grant anything, and several people can have the same email address or phone number. Only rows that are verified (`isVerified`) may be used for anything security-relevant (notifications with links, recovery, invitations); `isPrimary` is only the person's preference, and not something to trust.

`POST /v1/people` creates a person without a user (a contact). It needs a `displayName`, the other values are optional. Every value is the user's own, so a body with a `userId` or a source is ignored. `PUT /v1/people/{id}` replaces all values (a missing one is cleared, except the `displayName`, which is required) and needs `If-Match` like every update. In both, a new `locale` or `timeZone` must be in its list, with the same capitals (see Time Zones and Locales), or it is a 400 for that value; a saved one that isn't in it, e.g. from a token, can be sent again. People without a display name still exist, e.g. created by `POST /v1/users` or by registering with a token without a `name` (see Profile Claims). The values that come from the identity provider (see Profile Claims) are read-only: the request must send the same value, or it is a 400 for that value. Changing the person of an administrator needs an administrator, and a person can change their own person without `people.update` in the use case (the endpoint itself still requires it).

`PUT /v1/people/{id}/contact-details` replaces all email addresses and phone numbers and needs `people.update` and `people.read-contact-details` (as for the other changes, the use case itself does not for the caller's own person), and `If-Match` for the version of the person, which also covers its contact details. A list that is not empty has exactly one primary item, and a person has at most 10 addresses and 10 numbers, none twice (a login that brings a new address can still leave a person with an 11th row, and the list can then only be sent again after the user removes one of their own). A row that comes from the identity provider (see Profile Claims) must be sent again and keeps its text, source and verified flag (only its `isPrimary` changes; an address is matched ignoring case, a number exactly), or it is a 400 for that list. A row of the user is matched exactly, so an address sent in another case replaces the row with a new one. A new item is the user's own and unverified, whatever source, verified flag or id the body has. Sending the same values again changes nothing and keeps the version. A phone number is "+", the country code and the rest of the number, 2 to 15 digits in total, e.g. `+442079460958`. Anything else is a 400 for that number: spaces and punctuation are only removed from a number in a token (see Profile Claims).

`DELETE /v1/people/{id}` deletes a person and its contact details; for a person who belongs to a user it is a 409, delete the user instead.

### Time Zones and Locales

`GET /v1/iana-time-zones` returns the IANA time zones to choose from, ordered by name, for every registered user. Each has its name (e.g. `Europe/Amsterdam`), the code and name of its country (`UTC` has none), and a comment where a country has several. Like most lists it returns 50 by default. The maximum is 1000, which is more than there are, so `?Count=1000` returns all of them. See the [readme](../Infrastructure/Data/IanaTimeZones/README.md) of the file they come from for updating them.

`GET /v1/cldr-locales` does the same for the locales, ordered by tag (e.g. `nl-NL`). Only locales with a region are in it, because the region decides how dates are shown. They come from files in the API, not from the database ([readme](../Infrastructure/Data/CldrLocales/README.md)).

### Subject Claim

The subject is read from the `sub` claim, which can be changed with `Authentication:SubjectClaimType`. Use `oid` for Entra because its `sub` differs per app registration. Don't change this once users are registered, otherwise their logins no longer match.

### Profile Claims

The values about the person (name, locale, email address, ...) are read from the access token's claims. The claim names can be changed with `Authentication:ProfileClaimTypes:<Key>`; an empty value turns that claim off. All claims are optional, and a value that is empty, too long or has an invalid format is ignored. Spaces, `-`, `(`, `)` and `.` are first removed from a phone number; one with `(0)` is ignored, because it depends on the country whether that 0 belongs to the number.

| Key                   | Default                 |
|-----------------------|-------------------------|
| `DisplayName`         | `name`                  |
| `GivenName`           | `given_name`            |
| `FamilyName`          | `family_name`           |
| `Locale`              | `locale`                |
| `TimeZone`            | `zoneinfo`              |
| `Email`               | `email`                 |
| `EmailVerified`       | `email_verified`        |
| `PhoneNumber`         | `phone_number`          |
| `PhoneNumberVerified` | `phone_number_verified` |

The token's `iat` claim (not configurable) tells which of two tokens of one login is the newer. For example, Entra sends the locale in `xms_pl`: set `Authentication:ProfileClaimTypes:Locale` to `xms_pl`.

When registering, the `locale` and `timeZone` of the request fill in what the token doesn't have. They get the same checks as a claim: the format, but not whether they are in the lists, because a browser can report an old name such as `Asia/Calcutta`. An invalid one is ignored. They are the user's own values, so the user can change them, and a later token that has the value replaces it.

Map `EmailVerified` and `PhoneNumberVerified` only to a claim that means the user proved control of that exact address or number. A value counts as verified only when the claim is `true`, as a boolean or as text in any case (`"true"`, `"True"`); anything else, or no claim, is unverified. The same when the token has more than one value for the email address or phone number claim, or for its verified claim: the first value is stored, unverified. Never use Entra's `xms_edov`: it says the domain owner was verified, not the user. Leave both empty for Entra. When several issuers are trusted, they must all give these claims the same meaning.

A login's values are applied once, and after that only when that login's own claims change in a strictly newer token: the token's `iat` must be later than the stored one. A token with the same claims, an older token, or one issued in the same second never changes anything, so two tokens of one login with different values don't replace each other on every request. A token without a usable `iat` (missing, not a plain number, or in the future) is only applied when that login never applied a profile; the identity provider must send `iat` (RFC 9068 requires it in JWT access tokens), or a login whose values change can't refresh them. A login that never applied a profile and sends no profile claims at all changes nothing.

A value that is present is set and then belongs to the identity provider; a claim that disappears releases its value to the user (an email address or phone number is kept, unverified), also when the client asked for fewer scopes, so the token carries fewer claims. A changed email address or phone number replaces the old row (soft deleted). Each login keeps its own state, so switching between two logins changes nothing while their claims stay the same. When the logins send different values, the values of the login whose claims were applied last stay. A login that stops sending a value releases it, even if the user's other login set it, and the other login sets it again only after its own claims change. A failure while refreshing is logged and never blocks the request.

## Order of Lists

Most lists can be ordered with `OrderBy`, e.g. `?OrderBy=CreatedOn&Asc=false` for the newest first. The OpenAPI document has the values for each list. Without `Asc` the order is ascending. For more than one value, at most three, repeat both parameters: `?OrderBy=IsActive&Asc=false&OrderBy=Username&Asc=true` returns the active users first, and orders the users within each group by username.

The list of roles can put the best matches for its filter `NameContains` first, e.g. to suggest a few while someone is typing: `?NameContains=support&OrderBy=NameMatch&OrderBy=Name&Count=5`. `NameMatch` makes four groups, ignoring capitals: names that are exactly the text, names that start with it, names with a later word that starts with it (so with a space before it), and all others. `Name` then orders the names within each group. Without `NameContains` it is the same as `Name`.

Items for which all these values are the same also have a fixed order, so each item is on exactly one page, unless something changes between the requests (see [Dates](#dates)). Don't rely on what that order is: usually it is the one of their ids, and each database orders ids in its own way.

## Filters of Lists

The lists of users, people, roles, processes, labels and countries have the same filters for the id of an item (`Id`), and for when and by whom it was created and last modified (`CreatedOnMin`, `CreatedOnMax`, `CreatedById`, `CreatedByTypeKey`, and the same for `Modified`). An item has to match all filters of a request. The lists of users, people and roles can also return deleted items, and filter those by when and by whom they were deleted, see [Deleted Items](#deleted-items).

The list of users can also be filtered by a role that they have: by its id (`RoleId`, 1 to 50 values, for the users who have at least one of these roles) or by its exact name, ignoring capitals (`Role`). Use the id for anything that is kept, e.g. a link: it still finds the same role after it is renamed, and never another one that got its name. Together, a user has to match both. This shows who has which role, so both need the permission `users.read-access` as well as `users.read`, otherwise it is a 403. An id or name that no role has is an empty list, also that of a deleted role. Together with `Deleted` they also find the users who had the role when they were deleted, but not by a role that was deleted itself.

The filters that search in a text (`NameContains`, and `UsernameContains` for users) ignore capitals. A text that is longer than any name is a 400.

The ones by id and by type key can have up to 50 values, each as its own parameter (`?Id=...&Id=...`), and an item has to match one of them. Use several requests to look up more ids. Of these filters the list of entity types only has the one by id, because nothing records when and by whom one was created or modified. The type keys are those of `GET /v1/entity-types` (which needs the permission `entity-types.read`), e.g. `user` for items that were created by a user. An unknown key is a 400. See Dates for the filters with a date.

## Dates

Every date with a time in an answer is in UTC, e.g. `2026-12-09T15:05:00Z`. The API never converts it to another time zone, so a client that shows it to people does that itself, as the frontend does.

A date with a time in an address, such as the filter `CreatedOnMin`, can have any offset and is converted to UTC. It has exactly one notation: the date, the time with seconds, and the offset, e.g. `2026-12-09T15:05:00Z` or `2026-12-09T15:05:00-05:00`. Only decimals of the seconds are optional, so a date from an answer can be used as it is. Write the `+` of a positive offset as `%2B`, because a plain `+` in an address is a space. Anything else is a 400 for that parameter, also an empty value or more than one.

Lists can be filtered by when an item was created and last modified (`CreatedOnMin`, `CreatedOnMax`, `ModifiedOnMin` and `ModifiedOnMax`), and those with deleted items by when one was deleted (`DeletedOnMin` and `DeletedOnMax`). All of them include the moment itself. What counts as a modification of an item:

- A user: not a change of their roles, permissions or name (`displayName`, which belongs to their person).
- A role: also when it gets or loses a permission, but not when a user gets or loses the role.
- A person: also a change of their email addresses and phone numbers, and a request with a token whose profile claims changed (see Profile Claims), even if no value of the person changes.

To get what changed since the last time, from a list that can be ordered by `ModifiedOn` (users, people, roles, processes, labels and countries):

- Order by it with the newest first (`OrderBy=ModifiedOn&Asc=false`), and keep `ModifiedOnMin` the same for all pages. Increase `StartIndex` by the number of items that were received, because a page has at most 100 of them (300 for countries), also when `Count` is higher. Stop at an empty page. With the oldest first, items can be missed: an item that changes moves to the end, and all items after it move up.
- After all pages were received, let the next `ModifiedOnMin` be a few minutes before the newest `modified.on` of this time, because a change can become visible slightly after its date, and the clocks of servers can differ a little. Expect some items twice. If a page failed or nothing was received, use the same `ModifiedOnMin` again.
- Use `Deleted=Include`, which needs a permission (see [Deleted Items](#deleted-items)). Deleting an item also changes its `modified.on`, to the same moment as `deleted.on`, so the item is in the list again and its `deleted` object says that it was deleted. The lists of countries, labels and processes don't have this option: a country that the seeding deletes disappears from the list, and nothing deletes labels and processes.
- Leave out other filters whose outcome can change, e.g. `IsActive`, `Role`, `RoleId`, `Username` or `NameContains`, and check those values in the answer instead. An item that no longer matches such a filter disappears from the list without being noticed, and when that happens between two pages, another one can be missed, also the next time. Filters for when and by whom an item was created are fine, because those never change.

Without the permission, and for countries, labels and processes, deleted items are not in the list, and when one is deleted between two pages, another one can be missed, also the next time. So get the complete list now and then, and look up an id that isn't in it with the filter `Id` before treating it as deleted.

## Request Size

A request body over 100 KB is rejected with a 413 before the action runs (`ApiControllerBase` sets the limit for every action; an action that needs more sets its own `RequestSizeLimit`).

## Preventing Lost Updates

If two people edit the same item, the second one to save should not unknowingly undo the first one's change. Responses with an item that can be edited (currently those of `/v1/users`, `/v1/users/{id}/access`, `/v1/roles`, `/v1/people` and its contact details, and `/v1/me/person` and its contact details, but not their lists or `/v1/me`) therefore have an `ETag` header that identifies its version, and the request that updates the item must send that value back in the `If-Match` header (including the quotes):

| `If-Match`                                  | Response                                                                     |
|---------------------------------------------|------------------------------------------------------------------------------|
| current `ETag`                              | 200 with the updated item and its new `ETag`, or a 204 without them          |
| outdated `ETag`                             | 412, the client should retrieve the item again before making changes         |
| missing                                     | 428                                                                          |
| anything else, including `*` (any version)  | 400                                                                          |

The version covers the item's own record and what its updates save with it. A value shown from another record that the endpoint can't change may be in the model, and a change to it elsewhere doesn't change the `ETag`: the `displayName` of a user, which belongs to the user's person.

The version of a role also covers its permissions. So renaming it with an `ETag` from before one was added or removed is a 412, and nobody renames a role without knowing what it allows now. The other way around, changing several permissions with an `ETag` from before it was renamed is a 412 too. The requests that add or remove a single permission can't undo each other's changes, so they need no `If-Match`. When the role is changed at the same moment, the API tries them again, up to 10 times in all, before it answers with a 409.

The access of a user has no record of its own, so its version is calculated from everything in the answer of `/v1/users/{id}/access`, the versions of the roles, and how many roles and direct permissions the user ever had. So `POST /v1/users/{id}/access/changes` also notices something that was given and taken away again. It isn't the version of the user, because everyone who may see a user would then see when their access changes. The version is compared just before saving and not by the save itself. So these requests get a lock in the database first, one at a time for each user: of two at the same moment only one is saved, and the other gets a 412. One that has to wait too long (25 to 30 seconds) gets a 500, with nothing saved: try again. The requests that change several permissions of a role do the same, because SQL Server could otherwise end one of them with an error (a deadlock). A request for a single role or permission doesn't wait for this lock, so within the same milliseconds both can be saved: each one was allowed, and nobody gets the same role or permission twice. The version doesn't cover the permissions of a role that is being added, so the frontend loads that role again before it saves. The requests for a single role or permission need no `If-Match`.

The preferences of a user (see [Own Details](#own-details)) have no `ETag` and need no `If-Match`: only the user changes them, and the last request counts. A request always has everything for one list, or the theme with the main color. So a window that has been open for longer can also put back its older page size when only a column is changed there. Two requests that save the first choice for the same thing at the same moment, or a change during a reset, can give a 409: try again.

A deleted user, role or person (see [Deleted Items](#deleted-items)) also has an `ETag`, but it can't be used: every change of a deleted item is a 404.

See the [new entity guide](../../new-entity.md#updates) for adding this to other entities.

## Maintenance

The system has a mode, for example for while it is updated or its database is restored:

| Mode       | Requests that only read | Requests that change something                                        |
|------------|-------------------------|----------------------------------------------------------------------|
| `Normal`   | work                    | work                                                                 |
| `ReadOnly` | work                    | 403 `urn:problem-type:read-only`, except the [preferences](#own-details) |
| `Down`     | 503 `urn:problem-type:down` | 503 `urn:problem-type:down`                                      |

- `GET /v1/system-status` returns the mode, a message, and whether the caller can change them, to every registered user. Who can change them also sees when and by whom that was done last. `PUT /v1/system-status` changes both, and needs the permission `system.manage-mode`. The page "System" of the frontend does the same. These two requests work in every mode.
- The message is one line of at most 500 characters, and also in the `detail` of the 403 and the 503. While the system is down everyone who can sign in sees it, also someone who is disabled or never registered, so don't write anything internal in it. There is no planned time to start or end: write it in the message.
- Every answer to someone with a valid token has the header `System-Mode` with the mode, also an error, so clients notice a change without asking for it. An answer without a valid token (401), and the health checks, say nothing about the mode. Neither does the 500 when the mode can't be read because the database is unavailable.
- **Once `PUT /v1/system-status` has succeeded, nothing is saved anymore** that the mode doesn't allow, by any instance of the API. It waits for the changes that are busy, and new ones wait for it. If a change takes more than 30 seconds, the switch fails and nothing has changed: try again.
- The last request counts, so there is no `ETag`. Two requests that change the mode for the first time ever, at the same moment, can give a 409: try again.
- Every switch is logged as a warning, with the id of the user, the old and the new mode, and the message. That log is the only history.
- New details from someone's login (see [Profile Claims](#profile-claims)) are saved by their first request after the mode is normal again.
- What isn't found or isn't valid still gets its own error while the system is read-only, and a request that changes nothing succeeds.
- The 403 and the 503 have no `Retry-After`, because nobody knows when it works again. Don't repeat a refused request automatically.

`system.manage-mode` is as powerful as being an administrator: while the system isn't normal nobody can take a permission away from someone, so whoever has it can keep the site closed for everyone, until someone uses the [statement](#when-nobody-can-switch-back) below. Only give it to people whom you would also trust as an administrator.

### The Setting

The mode can also be set in the configuration, for when the database is unavailable: `SystemStatus:Mode` and `SystemStatus:Message`, or as environment variables `SystemStatus__Mode` and `SystemStatus__Message`.

- **The strictest of the two counts**, so the setting can only make the system stricter. `minimumMode` of `GET /v1/system-status` is the mode of the setting. A less strict mode can still be chosen, but it only counts once the setting is gone.
- It is read when the API starts, so restart every instance after changing it. An instance only knows its own setting, and doesn't wait for changes that are busy in another one. So for maintenance switch with `PUT /v1/system-status` first, and only then change the setting.
- A wrong value stops the API at the start, with an error. A misspelled name can't be noticed like that, so the API logs the mode of the setting when it starts (`Startup settings: system mode Down, ...`), as a warning when it isn't normal.
- With the setting on down the API doesn't use the database for the mode, and the readiness check is healthy without looking at the database. Otherwise an orchestrator restarts the API again and again while the database is unavailable. **So the health checks say nothing about the database then**, also not to monitoring. When only `PUT /v1/system-status` was used, they check the database as always.

### Steps for Maintenance

1. Switch to read-only, with a message that says what will happen and when. People can still look at things.
2. Switch to down when the work starts. If the database will be unavailable, also use the setting, as in the steps for a restore.
3. Do the work. The [DbUpdater](../Infrastructure.Tools.DbUpdater/README.md) works in every mode.
4. Switch to read-only, and look at the result.
5. Switch to normal.

A version of the API from before the modes doesn't know them, and saves in every mode. Stop all its instances before you rely on them.

### Steps for Restoring the Database

A restore also brings back old access: someone who was disabled, or lost a role, after the backup was made has it again. These steps take it away before the system opens.

1. **Switch to down** with `PUT /v1/system-status`, which waits for the changes that are busy. Only skip this when the database is already unavailable.
2. **Set the setting to down** and restart every instance. Check for each instance that its log says at the start that the mode is down, and that `GET /v1/system-status` has `"minimumMode":"Down"`. The header `System-Mode` proves nothing here, since the first step already made the system down. Without the database the status is a 500; then the log and the header are the proof.
3. **If the old database can still be read, make a backup of it, and write down whose access was taken away since the backup that you will restore**: disabled and deleted users, and removed roles and permissions. Otherwise use the log. If that isn't enough either, everyone except known administrators has to be disabled in step 6.
4. **Restore the database.** SQL Server needs it for itself, and the API still uses it to look up the user for `/v1/system-status`: stop the API, or only let administrators of the server in (`ALTER DATABASE ... SET RESTRICTED_USER WITH ROLLBACK IMMEDIATE`, and `SET MULTI_USER` afterwards). For Sqlite always stop the API first, and don't leave the old `-wal` and `-shm` files next to the restored one.
5. **Run the DbUpdater**, because an older backup can lack tables, and its users can have older passwords. For SQL Server do this after `SET MULTI_USER`, because it signs in as the user of the API to check the password. On another server than the one of the backup, run it with the connection string of the administrator.
6. **While the setting is still down, disable everyone of step 3**, with the first `UPDATE` of the [statement](#when-nobody-can-switch-back) below, or block their logins at the identity provider. Disabling is enough for now: correct their roles and permissions when the system is normal, and enable them again.
7. **Set the setting to read-only**, check it as in step 2, and look at the result. The mode in the restored database is probably normal, so removing the setting here would open the system completely. If the system is still down, the backup was made during maintenance: switch to another mode.
8. **Remove the setting**, restart every instance, and check in the same way that it is gone.

### Steps for Undoing a Release

When the older API still works with the current database, [as it should](../../migrations.md#the-previous-version-has-to-keep-working), only deploy that. The steps below are for when it doesn't. They delete everything that was saved in the new tables and columns, by everyone, since the release.

1. **Switch to down** with `PUT /v1/system-status`, and also set the setting to down, as in the first two steps for a restore. The database can be wrong for the current API until the older one is deployed.
2. **Make a backup.** Do this after switching to down, so that it has everything.
3. **Run the DbUpdater of the current, newer version** with `--target-migration` and the last migration of the older version (see [Going back to an earlier migration](../Infrastructure.Tools.DbUpdater/README.md#going-back-to-an-earlier-migration)). The older one can't undo a migration that it doesn't know. Check that its log only names the migrations that you expect.
4. **Deploy the older API**, still with the setting on down. If its DbUpdater runs too, that puts back the older reference data.
5. **Set the setting to read-only**, switch to read-only as well, and look at the result.
6. **Remove the setting**, and switch to normal.

If something goes wrong after step 2, restore the backup.

### When Nobody Can Switch Back

Someone with the password of the database can switch to normal and disable users, e.g. someone who keeps closing the system. (When there is only no administrator left who can sign in, the DbUpdater can [make one](../Infrastructure.Tools.DbUpdater/README.md#first-administrator), in every mode.) Leave out the first `UPDATE` when nobody has to be disabled, and the second one to only disable users. For SQL Server:

```sql
SET XACT_ABORT ON;
BEGIN TRANSACTION;
UPDATE app.Users SET IsActive = 0 WHERE Username IN ('first-username', 'second-username');
UPDATE app.SystemStatuses SET Mode = 0, Message = NULL;
COMMIT;
```

For Sqlite:

```sql
BEGIN IMMEDIATE;
UPDATE Users SET IsActive = 0 WHERE Username IN ('first-username', 'second-username');
UPDATE SystemStatuses SET Mode = 0, Message = NULL;
COMMIT;
```

- The first `UPDATE` has to change as many records as there are usernames, and the second one exactly 1. Check this: a misspelled username isn't an error.
- Use the username and not the id: Sqlite has the ids in capitals and the API returns them in lowercase, so a copied one changes nothing.
- Look at the mode afterwards. A request that was already allowed can still switch once more; then use the statement again.
- The setting still counts, so remove it if there is one.
- This isn't logged, and the site still shows who changed the mode and the user before.

### What the Modes Don't Do

- They protect against accidents, not against someone with the password of the database.
- The API itself has to be running. While it is stopped or replaced, clients get the error of the gateway, and while the identity provider is unavailable nobody can sign in.
- Requests that were already reading when the system went down finish.
- While the system isn't normal nobody's access can be taken away. Switch to normal for a moment, switch to down, or block the login at the identity provider.
- Code that changes the database without `SaveChanges`, see [CLAUDE.md](../../CLAUDE.md) (Read-only and down).

## Rate Limiting

Neither the API nor the [BFF](../Bff/README.md) limits how many requests a client can send. That is left to the API gateway or reverse proxy in front of them when deployed (e.g. Azure API Management), so requests over the limit never reach the applications. Every request costs the API three database queries just to look up the mode of the system, the user and their permissions, and registering (`POST /v1/me`) is open to anyone with a valid token, so don't deploy without it.

- The requests that change several roles or permissions of the same user or role wait for each other, and each one that waits keeps a connection to the database. So someone who may change access and sends very many at once can use up all connections (100 per instance by default with SQL Server), and then other requests fail for a while too.
- Limit requests to both the BFF and the API. Browsers only talk to the BFF, which also handles signing in and the frontend files itself.
- Requests forwarded by the BFF all come from the BFF's address, so a limit per IP address in front of the API would apply to all users together. Key that limit on the user instead, e.g. the `sub` claim of the access token. API Management accepts any value as the key ([rate-limit-by-key](https://learn.microsoft.com/en-us/azure/api-management/rate-limit-by-key-policy)), and rejects requests over the limit with a 429.
- Gateway counts are approximate, and API Management counts separately at each gateway (e.g. per region).
- Without a gateway, ASP.NET Core's own [rate limiting middleware](https://learn.microsoft.com/en-us/aspnet/core/performance/rate-limit) can be added to the applications instead.
