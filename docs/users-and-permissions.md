# Users and Permissions

## Users

A login at the identity provider is linked to a user by the token's issuer and subject (the `UserIdentity` entity). Anyone with a valid token can register once using `POST /v1/me` with a username, which creates the user and the link. It can also send the `locale` and `timeZone` of the browser, which are used where the token has none (see [Profile Claims](authentication.md#profile-claims)). `GET /v1/me/username-suggestion` suggests a username, made from the token: the username at the identity provider, the first part of the email address, or the name. There is no suggestion when none of them gives a good username, e.g. because of a letter that a username can't have. It doesn't say whether the username is taken, because otherwise anyone with a valid token could find out which usernames exist without registering. Others see the username, and changing it later needs the permission `users.update`. The login of a disabled or deleted user stays linked, so it can't be used to register again. `GET /v1/me` returns the calling user with their permissions, the locale and time zone of their person, which the client uses to show dates, and how they want to see the frontend (see [Own Details](#own-details)).

Requests with a valid token but without access get a 403 response with one of these problem `type` values:

| Type                                   | Meaning                                                         |
|----------------------------------------|-----------------------------------------------------------------|
| `urn:problem-type:user-not-registered` | no user is linked to the login, the client can offer to register |
| `urn:problem-type:user-not-active`     | the linked user is disabled or deleted                          |
| `urn:problem-type:permission-required` | the user does not have a permission that is needed, or only an administrator can do this; `detail` says more |

A 403 with another `type` means that the token doesn't say who the user is, e.g. because the subject claim is missing.

The general text of the OpenAPI document ([OpenApiGeneralInformation](../src/Api/Common/OpenApiGeneralInformation.cs)) explains the same types to callers, so change both. A 404 of an entity type, label, process, user, person, role or permission and every 409 also have their own type for each reason, which are only listed there and in [ProblemTypes](../src/Api/Common/ProblemTypes.cs).

### Changing Users

| Request                              | Permission      | Effect                                                                                                           |
|--------------------------------------|-----------------|------------------------------------------------------------------------------------------------------------------|
| `PUT /v1/users/{id}`                 | `users.update`  | changes the username, see [Preventing Lost Updates](../src/Api/README.md#preventing-lost-updates) for the required `If-Match` header                   |
| `PUT /v1/users/{id}/disabled`        | `users.disable` | disables the user, who keeps their login, roles and permissions for when they are enabled again                  |
| `DELETE /v1/users/{id}/disabled`     | `users.disable` | enables the user again                                                                                           |
| `DELETE /v1/users/{id}`              | `users.delete`  | deletes the user and their person: they can't be restored, and their username and login can't be used for another user. The records are kept, and can be read with a permission (see [Deleted Items](#deleted-items)) |

Disabling and deleting take effect with the user's next request. Only administrators can make these changes to an administrator.

### Own Details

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

## Permissions

A newly registered user can only use `/v1/me` and the addresses below it, `/v1/iana-time-zones`, `/v1/cldr-locales` and `GET /v1/system-status`. Everything else needs a [permission](../src/Domain/Authorization/Permissions.cs), which users get from their roles or directly. The `Administrator` role has all of them, see the DbUpdater [readme](../src/Infrastructure.Tools.DbUpdater/README.md#first-administrator) for creating the first administrator. Permissions are looked up for every request, so changes apply immediately.

Roles and their permissions are managed with `/v1/roles`, and the roles and direct permissions of a user with `/v1/users/{id}/roles` and `/v1/users/{id}/permissions` (one at a time) or `POST /v1/users/{id}/access/changes` (several at once). `/v1/users/{id}/access` shows a user's username and where their permissions come from, and `/v1/permissions` lists what can be given, with a description of what each permission allows:

- Seeing the access of users and changing it are two permissions, and neither one includes the other: `users.read-access` is for `/v1/users/{id}/access` and the filters `Role` and `RoleId` of `/v1/users`, and `users.manage-access` for the requests that give or take away something. The frontend only shows someone's access with the first one, so there it takes both to change it, and also `roles.read` to add something. That isn't what protects access: with only `users.manage-access` someone can still change it with a request to the API, within the rules below. Only `POST /v1/users/{id}/access/changes` needs both, because it needs the `ETag` of the access.
- `POST /v1/users/{id}/access/changes` and `POST /v1/roles/{id}/permissions/changes` allow exactly what the requests for a single role or permission allow, and save everything or nothing. They have at most 100 items per list. A body can be sent slowly, so for these requests, and for creating a role with permissions, the API reads the access of the caller again after it: what was taken away from them in the meantime no longer counts.
- Someone who may change access, or rename users or roles, can keep doing that, so that every request with an `ETag` that involves it gets a 412. The log shows every change and who made it. If trying again doesn't help, first disable them: that needs no `ETag`.
- Everyone can see their own access with `GET /v1/me/access`: the names of their roles, and which permissions each of these has. So the name of a role isn't the place for a remark about the people who have it.
- Who is an administrator can also be found out without `users.read-access`: someone who may change, disable or delete users gets a different answer for an administrator.
- Nobody can give out a permission they don't have themselves, whether directly, by adding it to a role or by giving someone a role.
- `PUT /v1/roles/{id}` renames a role, see [Preventing Lost Updates](../src/Api/README.md#preventing-lost-updates) for the required `If-Match` header. It needs `roles.manage` and `roles.read`, because the response has the permissions of the role, and the caller needs to have all of these permissions as well. Otherwise someone could exchange the names of a harmless and a powerful role, so that others give out the powerful one by mistake. The old and the new name are in the log, with who changed it.
- Renaming only checks the permissions that a role has at that moment, and permissions can be taken away from a role without having them. So before giving a role more permissions, or back what it lost, check who has it, with the filter `RoleId` of `/v1/users`: its name can be the one that another role had before (the log says who renamed a role).
- A role can only be deleted while no user has it. When someone renames it or changes its permissions at the same moment, that is a 409 too: try again.
- `system.manage-mode` is for making the system read-only or taking it down. Someone who has it can keep the site closed for everyone, see [Maintenance](maintenance.md).
- The `Administrator` role can't be renamed, changed or deleted. Only administrators can give it to someone or take it away, and the last administrator who can sign in can't be removed, disabled or deleted.

Every endpoint must state who can call it, normally with `[RequirePermission(...)]` (see [AccessAttributes.cs](../src/Api/Common/AccessAttributes.cs)). A test fails for endpoints that don't.

### Deleted Items

Deleting a user, person or role keeps its record. The lists of users, people and roles, and the requests for a single one (e.g. `GET /v1/users/{id}`), have the option `Deleted` to return them:

| `Deleted`             | Returns                                                                              |
|-----------------------|--------------------------------------------------------------------------------------|
| `Exclude` or not sent | only items that aren't deleted, also for someone who may read deleted ones           |
| `Include`             | all items; the deleted ones have a `deleted` object that says when and by whom       |
| `Only`                | only deleted items                                                                   |

A single item that the option leaves out is a 404: a deleted one without the option, and one that isn't deleted with `Only`. `/v1/me` and `/v1/me/person` don't have the option.

A deleted person has the contact details that they had when they were deleted, not the ones that were removed before (`people.read-contact-details` is still needed). A deleted role has the permissions that it had when it was deleted.

The lists can filter deleted items by when and by whom they were deleted (`DeletedOnMin`, `DeletedOnMax`, `DeletedById` and `DeletedByTypeKey`). These filters can only be used with `Include` or `Only`, otherwise they are a 400, and they only find deleted items, also with `Include`. The lists can also be ordered by `DeletedOn`. Items that aren't deleted have no such date: they come first, or last with the newest first (`Asc=false`).

`Include` and `Only` need a permission in addition to the one to read the items: `users.read-deleted`, `people.read-deleted` or `roles.read-deleted`. Without it the answer is a 403 (`urn:problem-type:permission-required`) that names it, whether or not there are deleted items, and the same for every id. Before giving someone one of these permissions:

- Administrators have them, like every permission. So they can see the names, contact details, locale and time zone of deleted people. Everyone else needs to be given them.
- They are for everything that was ever deleted, because the records are never erased. `people.read-deleted` shows the names, locale and time zone of all deleted people, and also their contact details to someone who has `people.read-contact-details`.
- Related values are shown as for items that aren't deleted. `users.read-deleted` alone shows the `displayName` and `personId` of a deleted user, and `people.read-deleted` alone the `userId` of a deleted person, which tells that this user was deleted too.
- A deleted item can only be read. It can't be changed, deleted again or given to anyone (a role): that is a 404, as if it doesn't exist (or a 400 for a role in `POST /v1/users/{id}/access/changes`). A deleted user or role still grants nothing.

Every valid request with `Include` or `Only` from someone who may read the items is logged with the id of that user, and for a single item also its id, also when it is refused because of this permission. This line has no names or filters, so for a list it doesn't say which items were asked for or returned.

## Items That Are Only To Look At

The api can't add or change these items. The records of countries, processes and labels say when and by whom they were created and last modified, those of entity types don't.

| Permission          | Allows                                                                                                                   |
|---------------------|--------------------------------------------------------------------------------------------------------------------------|
| `countries.read`    | `GET /v1/iso3166-countries`                                                                                              |
| `entity-types.read` | `GET /v1/entity-types` and `GET /v1/entity-types/{id}`                                                                   |
| `labels.read`       | `GET /v1/labels` and `GET /v1/labels/{id}`: names that can be shown as who did something when it wasn't a user, e.g. "System" |
| `processes.read`    | `GET /v1/processes` and `GET /v1/processes/{id}`: what the system did by itself, e.g. filling the database, with the error of one that failed |

Someone without the permission still sees the name of a label or process in the `by` of other items, only not the label or process itself.

The `message` of a process that failed is the text of the error that stopped it, at most 250 characters. It can contain names of tables, servers or files, or a value that was being saved. When the first administrator can't be created, it can contain their username, or the login (issuer and subject) that is already in use. So be careful to whom you give `processes.read`. The status `Started` can also be a process that crashed, because then nothing records its end.

## People

A person holds the personal values of a user (names, locale, time zone, email addresses and phone numbers). Every user has one person, and a person can exist without a user. Permissions:

| Permission                    | Allows                                                                                                       |
|-------------------------------|--------------------------------------------------------------------------------------------------------------|
| `people.read`                 | `GET /v1/people` and `GET /v1/people/{id}`: names, locale and time zone                                       |
| `people.read-contact-details` | the email addresses and phone numbers in `GET /v1/people/{id}`; for changing them also `people.update` is needed |
| `people.read-deleted`         | also deleted people in `GET /v1/people` and `GET /v1/people/{id}`, in addition to `people.read` (see [Deleted Items](#deleted-items)) |
| `people.create`               | `POST /v1/people`                                                                                             |
| `people.update`               | `PUT /v1/people/{id}` and `PUT /v1/people/{id}/contact-details`                                               |
| `people.delete`               | `DELETE /v1/people/{id}`                                                                                      |

Without `people.read-contact-details` the response has no `emailAddresses` and `phoneNumbers` at all (they are not empty lists); a person's own details are the exception. A deleted person has the ones that they had when they were deleted. Everyone with `people.read` also sees when, and by whom, a person (including its contact details) was last changed, and the `userId` of the user the person belongs to. `/v1/users` shows a user's `personId` and `displayName` only, never contact details.

Contact values never identify a login, link accounts or grant anything, and several people can have the same email address or phone number. Only rows that are verified (`isVerified`) may be used for anything security-relevant (notifications with links, recovery, invitations); `isPrimary` is only the person's preference, and not something to trust.

`POST /v1/people` creates a person without a user (a contact). It needs a `displayName`, the other values are optional. Every value is the user's own, so a body with a `userId` or a source is ignored. `PUT /v1/people/{id}` replaces all values (a missing one is cleared, except the `displayName`, which is required) and needs `If-Match` like every update. In both, a new `locale` or `timeZone` must be in its list, with the same capitals (see [Time Zones and Locales](../src/Api/README.md#time-zones-and-locales)), or it is a 400 for that value; a saved one that isn't in it, e.g. from a token, can be sent again. People without a display name still exist, e.g. created by `POST /v1/users` or by registering with a token without a `name` (see [Profile Claims](authentication.md#profile-claims)). The values that come from the identity provider (see [Profile Claims](authentication.md#profile-claims)) are read-only: the request must send the same value, or it is a 400 for that value. Changing the person of an administrator needs an administrator, and a person can change their own person without `people.update` in the use case (the endpoint itself still requires it).

`PUT /v1/people/{id}/contact-details` replaces all email addresses and phone numbers and needs `people.update` and `people.read-contact-details` (as for the other changes, the use case itself does not for the caller's own person), and `If-Match` for the version of the person, which also covers its contact details. A list that is not empty has exactly one primary item, and a person has at most 10 addresses and 10 numbers, none twice (a login that brings a new address can still leave a person with an 11th row, and the list can then only be sent again after the user removes one of their own). A row that comes from the identity provider (see [Profile Claims](authentication.md#profile-claims)) must be sent again and keeps its text, source and verified flag (only its `isPrimary` changes; an address is matched ignoring case, a number exactly), or it is a 400 for that list. A row of the user is matched exactly, so an address sent in another case replaces the row with a new one. A new item is the user's own and unverified, whatever source, verified flag or id the body has. Sending the same values again changes nothing and keeps the version. A phone number is "+", the country code and the rest of the number, 2 to 15 digits in total, e.g. `+442079460958`. Anything else is a 400 for that number: spaces and punctuation are only removed from a number in a token (see [Profile Claims](authentication.md#profile-claims)).

`DELETE /v1/people/{id}` deletes a person. Their contact details stay as they are, but can only be read together with the deleted person (see [Deleted Items](#deleted-items)). For a person who belongs to a user it is a 409, delete the user instead.
