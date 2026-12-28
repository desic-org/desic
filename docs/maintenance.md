# Maintenance

The system has a mode, for example for while it is updated or its database is restored:

| Mode       | Requests that only read | Requests that change something                                        |
|------------|-------------------------|----------------------------------------------------------------------|
| `Normal`   | work                    | work                                                                 |
| `ReadOnly` | work                    | 403 `urn:problem-type:read-only`, except the [preferences](users-and-permissions.md#own-details) |
| `Down`     | 503 `urn:problem-type:down` | 503 `urn:problem-type:down`                                      |

- `GET /v1/system-status` returns the mode, a message, and whether the caller can change them, to every registered user. Who can change them also sees when and by whom that was done last. `PUT /v1/system-status` changes both, and needs the permission `system.manage-mode`. The page "System" of the frontend does the same. These two requests work in every mode.
- The message is one line of at most 500 characters, and also in the `detail` of the 403 and the 503. While the system is down everyone who can sign in sees it, also someone who is disabled or never registered, so don't write anything internal in it. There is no planned time to start or end: write it in the message.
- Every answer to someone with a valid token has the header `System-Mode` with the mode, also an error, so clients notice a change without asking for it. An answer without a valid token (401), and the health checks, say nothing about the mode. Neither does the 500 when the mode can't be read because the database is unavailable.
- **Once `PUT /v1/system-status` has succeeded, nothing is saved anymore** that the mode doesn't allow, by any instance of the API. It waits for the changes that are busy, and new ones wait for it. If a change takes more than 30 seconds, the switch fails and nothing has changed: try again.
- The last request counts, so there is no `ETag`. Two requests that change the mode for the first time ever, at the same moment, can give a 409: try again.
- Every switch is logged as a warning, with the id of the user, the old and the new mode, and the message. That log is the only history.
- New details from someone's login (see [Profile Claims](authentication.md#profile-claims)) are saved by their first request after the mode is normal again.
- What isn't found or isn't valid still gets its own error while the system is read-only, and a request that changes nothing succeeds.
- The 403 and the 503 have no `Retry-After`, because nobody knows when it works again. Don't repeat a refused request automatically.

`system.manage-mode` is as powerful as being an administrator: while the system isn't normal nobody can take a permission away from someone, so whoever has it can keep the site closed for everyone, until someone uses the [statement](#when-nobody-can-switch-back) below. Only give it to people whom you would also trust as an administrator.

## The Setting

The mode can also be set in the configuration, for when the database is unavailable: `SystemStatus:Mode` and `SystemStatus:Message`, or as environment variables `SystemStatus__Mode` and `SystemStatus__Message`.

- **The strictest of the two counts**, so the setting can only make the system stricter. `minimumMode` of `GET /v1/system-status` is the mode of the setting. A less strict mode can still be chosen, but it only counts once the setting is gone.
- It is read when the API starts, so restart every instance after changing it. An instance only knows its own setting, and doesn't wait for changes that are busy in another one. So for maintenance switch with `PUT /v1/system-status` first, and only then change the setting.
- A wrong value stops the API at the start, with an error. A misspelled name can't be noticed like that, so the API logs the mode of the setting when it starts (`Startup settings: system mode Down, ...`), as a warning when it isn't normal.
- With the setting on down the API doesn't use the database for the mode, and the readiness check is healthy without looking at the database. Otherwise an orchestrator restarts the API again and again while the database is unavailable. **So the health checks say nothing about the database then**, also not to monitoring. When only `PUT /v1/system-status` was used, they check the database as always.

## Steps for Maintenance

1. Switch to read-only, with a message that says what will happen and when. People can still look at things.
2. Switch to down when the work starts. If the database will be unavailable, also use the setting, as in the steps for a restore.
3. Do the work. The [DbUpdater](../src/Infrastructure.Tools.DbUpdater/README.md) works in every mode.
4. Switch to read-only, and look at the result.
5. Switch to normal.

A version of the API from before the modes doesn't know them, and saves in every mode. Stop all its instances before you rely on them.

## Steps for Restoring the Database

A restore also brings back old access: someone who was disabled, or lost a role, after the backup was made has it again. These steps take it away before the system opens.

1. **Switch to down** with `PUT /v1/system-status`, which waits for the changes that are busy. Only skip this when the database is already unavailable.
2. **Set the setting to down** and restart every instance. Check for each instance that its log says at the start that the mode is down, and that `GET /v1/system-status` has `"minimumMode":"Down"`. The header `System-Mode` proves nothing here, since the first step already made the system down. Without the database the status is a 500; then the log and the header are the proof.
3. **If the old database can still be read, make a backup of it, and write down whose access was taken away since the backup that you will restore**: disabled and deleted users, and removed roles and permissions. Otherwise use the log. If that isn't enough either, everyone except known administrators has to be disabled in step 6.
4. **Restore the database.** SQL Server needs it for itself, and the API still uses it to look up the user for `/v1/system-status`: stop the API, or only let administrators of the server in (`ALTER DATABASE ... SET RESTRICTED_USER WITH ROLLBACK IMMEDIATE`, and `SET MULTI_USER` afterwards). For Sqlite always stop the API first, and don't leave the old `-wal` and `-shm` files next to the restored one.
5. **Run the DbUpdater**, because an older backup can lack tables, and its users can have older passwords. For SQL Server do this after `SET MULTI_USER`, because it signs in as the user of the API to check the password. On another server than the one of the backup, run it with the connection string of the administrator.
6. **While the setting is still down, disable everyone of step 3**, with the first `UPDATE` of the [statement](#when-nobody-can-switch-back) below, or block their logins at the identity provider. Disabling is enough for now: correct their roles and permissions when the system is normal, and enable them again.
7. **Set the setting to read-only**, check it as in step 2, and look at the result. The mode in the restored database is probably normal, so removing the setting here would open the system completely. If the system is still down, the backup was made during maintenance: switch to another mode.
8. **Remove the setting**, restart every instance, and check in the same way that it is gone.

## Steps for Undoing a Release

When the older API still works with the current database, [as it should](../migrations.md#the-previous-version-has-to-keep-working), only deploy that. The steps below are for when it doesn't. They delete everything that was saved in the new tables and columns, by everyone, since the release.

1. **Switch to down** with `PUT /v1/system-status`, and also set the setting to down, as in the first two steps for a restore. The database can be wrong for the current API until the older one is deployed.
2. **Make a backup.** Do this after switching to down, so that it has everything.
3. **Run the DbUpdater of the current, newer version** with `--target-migration` and the last migration of the older version (see [Going back to an earlier migration](../src/Infrastructure.Tools.DbUpdater/README.md#going-back-to-an-earlier-migration)). The older one can't undo a migration that it doesn't know. Check that its log only names the migrations that you expect.
4. **Deploy the older API**, still with the setting on down. If its DbUpdater runs too, that puts back the older reference data.
5. **Set the setting to read-only**, switch to read-only as well, and look at the result.
6. **Remove the setting**, and switch to normal.

If something goes wrong after step 2, restore the backup.

## When Nobody Can Switch Back

Someone with the password of the database can switch to normal and disable users, e.g. someone who keeps closing the system. (When there is only no administrator left who can sign in, the DbUpdater can [make one](../src/Infrastructure.Tools.DbUpdater/README.md#first-administrator), in every mode.) Leave out the first `UPDATE` when nobody has to be disabled, and the second one to only disable users. For SQL Server:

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

## What the Modes Don't Do

- They protect against accidents, not against someone with the password of the database.
- The API itself has to be running. While it is stopped or replaced, clients get the error of the gateway, and while the identity provider is unavailable nobody can sign in.
- Requests that were already reading when the system went down finish.
- While the system isn't normal nobody's access can be taken away. Switch to normal for a moment, switch to down, or block the login at the identity provider.
- Code that changes the database without `SaveChanges`, see [CLAUDE.md](../CLAUDE.md) (Read-only and down).
