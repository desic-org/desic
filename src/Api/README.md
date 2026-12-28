# API Project

These topics have a document of their own:

- [Authentication](../../docs/authentication.md): access tokens and their claims
- [Users and Permissions](../../docs/users-and-permissions.md): users, roles, permissions, deleted items and people
- [Maintenance](../../docs/maintenance.md): making the system read-only, taking it down, restoring the database and undoing a release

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

Everyone who gets the document can read all permissions and rules in it. So for an API that isn't public, decide who can get it. The rules for its texts are in [new-entity.md](../../docs/new-entity.md#openapi-texts).

## Time Zones and Locales

`GET /v1/iana-time-zones` returns the IANA time zones to choose from, ordered by name, for every registered user. Each has its name (e.g. `Europe/Amsterdam`), the code and name of its country (`UTC` has none), and a comment where a country has several. Like most lists it returns 50 by default. The maximum is 1000, which is more than there are, so `?Count=1000` returns all of them. See the [readme](../Infrastructure/Data/IanaTimeZones/README.md) of the file they come from for updating them.

`GET /v1/cldr-locales` does the same for the locales, ordered by tag (e.g. `nl-NL`). Only locales with a region are in it, because the region decides how dates are shown. They come from files in the API, not from the database ([readme](../Infrastructure/Data/CldrLocales/README.md)).

## Order of Lists

Most lists can be ordered with `OrderBy`, e.g. `?OrderBy=CreatedOn&Asc=false` for the newest first. The OpenAPI document has the values for each list. Without `Asc` the order is ascending. For more than one value, at most three, repeat both parameters: `?OrderBy=IsActive&Asc=false&OrderBy=Username&Asc=true` returns the active users first, and orders the users within each group by username.

The list of roles can put the best matches for its filter `NameContains` first, e.g. to suggest a few while someone is typing: `?NameContains=support&OrderBy=NameMatch&OrderBy=Name&Count=5`. `NameMatch` makes four groups, ignoring capitals: names that are exactly the text, names that start with it, names with a later word that starts with it (so with a space before it), and all others. `Name` then orders the names within each group. Without `NameContains` it is the same as `Name`.

Items for which all these values are the same also have a fixed order, so each item is on exactly one page, unless something changes between the requests (see [Dates](#dates)). Don't rely on what that order is: usually it is the one of their ids, and each database orders ids in its own way.

## Filters of Lists

The lists of users, people, roles, processes, labels and countries have the same filters for the id of an item (`Id`), and for when and by whom it was created and last modified (`CreatedOnMin`, `CreatedOnMax`, `CreatedById`, `CreatedByTypeKey`, and the same for `Modified`). An item has to match all filters of a request. The lists of users, people and roles can also return deleted items, and filter those by when and by whom they were deleted, see [Deleted Items](../../docs/users-and-permissions.md#deleted-items).

The list of users can also be filtered by a role that they have: by its id (`RoleId`, 1 to 50 values, for the users who have at least one of these roles) or by its exact name, ignoring capitals (`Role`). Use the id for anything that is kept, e.g. a link: it still finds the same role after it is renamed, and never another one that got its name. Together, a user has to match both. This shows who has which role, so both need the permission `users.read-access` as well as `users.read`, otherwise it is a 403. An id or name that no role has is an empty list, also that of a deleted role. Together with `Deleted` they also find the users who had the role when they were deleted, but not by a role that was deleted itself.

The filters that search in a text (`NameContains`, and `UsernameContains` for users) ignore capitals. A text that is longer than any name is a 400.

The ones by id and by type key can have up to 50 values, each as its own parameter (`?Id=...&Id=...`), and an item has to match one of them. Use several requests to look up more ids. Of these filters the list of entity types only has the one by id, because nothing records when and by whom one was created or modified. The type keys are those of `GET /v1/entity-types` (which needs the permission `entity-types.read`), e.g. `user` for items that were created by a user. An unknown key is a 400. See Dates for the filters with a date.

## Dates

Every date with a time in an answer is in UTC, e.g. `2026-12-09T15:05:00Z`. The API never converts it to another time zone, so a client that shows it to people does that itself, as the frontend does.

A date with a time in an address, such as the filter `CreatedOnMin`, can have any offset and is converted to UTC. It has exactly one notation: the date, the time with seconds, and the offset, e.g. `2026-12-09T15:05:00Z` or `2026-12-09T15:05:00-05:00`. Only decimals of the seconds are optional, so a date from an answer can be used as it is. Write the `+` of a positive offset as `%2B`, because a plain `+` in an address is a space. Anything else is a 400 for that parameter, also an empty value or more than one.

Lists can be filtered by when an item was created and last modified (`CreatedOnMin`, `CreatedOnMax`, `ModifiedOnMin` and `ModifiedOnMax`), and those with deleted items by when one was deleted (`DeletedOnMin` and `DeletedOnMax`). All of them include the moment itself. What counts as a modification of an item:

- A user: not a change of their roles, permissions or name (`displayName`, which belongs to their person).
- A role: also when it gets or loses a permission, but not when a user gets or loses the role.
- A person: also a change of their email addresses and phone numbers, and a request with a token whose profile claims changed (see [Profile Claims](../../docs/authentication.md#profile-claims)), even if no value of the person changes.

To get what changed since the last time, from a list that can be ordered by `ModifiedOn` (users, people, roles, processes, labels and countries):

- Order by it with the newest first (`OrderBy=ModifiedOn&Asc=false`), and keep `ModifiedOnMin` the same for all pages. Increase `StartIndex` by the number of items that were received, because a page has at most 100 of them (300 for countries), also when `Count` is higher. Stop at an empty page. With the oldest first, items can be missed: an item that changes moves to the end, and all items after it move up.
- After all pages were received, let the next `ModifiedOnMin` be a few minutes before the newest `modified.on` of this time, because a change can become visible slightly after its date, and the clocks of servers can differ a little. Expect some items twice. If a page failed or nothing was received, use the same `ModifiedOnMin` again.
- Use `Deleted=Include`, which needs a permission (see [Deleted Items](../../docs/users-and-permissions.md#deleted-items)). Deleting an item also changes its `modified.on`, to the same moment as `deleted.on`, so the item is in the list again and its `deleted` object says that it was deleted. The lists of countries, labels and processes don't have this option: a country that the seeding deletes disappears from the list, and nothing deletes labels and processes.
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

The preferences of a user (see [Own Details](../../docs/users-and-permissions.md#own-details)) have no `ETag` and need no `If-Match`: only the user changes them, and the last request counts. A request always has everything for one list, or the theme with the main color. So a window that has been open for longer can also put back its older page size when only a column is changed there. Two requests that save the first choice for the same thing at the same moment, or a change during a reset, can give a 409: try again.

A deleted user, role or person (see [Deleted Items](../../docs/users-and-permissions.md#deleted-items)) also has an `ETag`, but it can't be used: every change of a deleted item is a 404.

See the [new entity guide](../../docs/new-entity.md#updates) for adding this to other entities.

## Rate Limiting

Neither the API nor the [BFF](../Bff/README.md) limits how many requests a client can send. That is left to the API gateway or reverse proxy in front of them when deployed (e.g. Azure API Management), so requests over the limit never reach the applications. Every request costs the API three database queries just to look up the mode of the system, the user and their permissions, and registering (`POST /v1/me`) is open to anyone with a valid token, so don't deploy without it.

- The requests that change several roles or permissions of the same user or role wait for each other, and each one that waits keeps a connection to the database. So someone who may change access and sends very many at once can use up all connections (100 per instance by default with SQL Server), and then other requests fail for a while too.
- Limit requests to both the BFF and the API. Browsers only talk to the BFF, which also handles signing in and the frontend files itself.
- Requests forwarded by the BFF all come from the BFF's address, so a limit per IP address in front of the API would apply to all users together. Key that limit on the user instead, e.g. the `sub` claim of the access token. API Management accepts any value as the key ([rate-limit-by-key](https://learn.microsoft.com/en-us/azure/api-management/rate-limit-by-key-policy)), and rejects requests over the limit with a 429.
- Gateway counts are approximate, and API Management counts separately at each gateway (e.g. per region).
- Without a gateway, ASP.NET Core's own [rate limiting middleware](https://learn.microsoft.com/en-us/aspnet/core/performance/rate-limit) can be added to the applications instead.
