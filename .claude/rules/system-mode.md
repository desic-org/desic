---
paths:
  - "src/**/*SystemMode*.cs"
  - "src/**/*SystemStatus*.cs"
  - "src/{Domain,Application}/SystemStatuses/**/*.cs"
  - "src/**/*SavedWhileReadOnly*.cs"
  - "src/Infrastructure.Data.Providers/**/*.cs"
  - "src/web/src/{app,system}/**/*"
  - "src/web/src/shared/systemMode*"
  - "test/**/SystemStatuses/**/*.cs"
  - "test/**/*{SystemMode,SystemStatus,SavedWhileReadOnly}*.cs"
  - "docs/maintenance.md"
---

# Read-only and Down

The system has a mode (`SystemMode`): normal, read-only or down. The steps for maintenance and for restoring a database are in `docs/maintenance.md`.

- The mode is in the only record of `SystemStatuses` (none means normal) and in the configuration (`SystemStatus:Mode` and `SystemStatus:Message`, for when the database is unavailable; read at the start). The strictest one counts (`CurrentSystemStatus.Create`), and a mode that this version doesn't know counts as down.
- `GET` and `PUT /v1/system-status` read and change it, the latter with `system.manage-mode`.

## Saving

- `SystemModeInterceptor` (Infrastructure) refuses every `SaveChanges` that the mode doesn't allow with a `SystemModeException`, so a use case doesn't check the mode itself. The Api turns it into a 403 (read-only) or 503 (down) with a problem type (`SystemModeProblems`). A job has to decide itself whether to try again later.
- It reads the mode in the transaction of the save, with a lock until its end. So after a switch nothing is saved anymore, by any instance.
- `ExecuteUpdate`, `ExecuteDelete` and sql commands skip the check. So only seeding and migrating change something with them, and requests only use them for a lock and to read the mode. `UncheckedChangesTests` has the list of every use: read its comment before adding one.
- A `TransactionScope` is an error. Use `Database.BeginTransaction`.
- Only entities with `ISavedWhileReadOnly` can be saved while the system is read-only. Apart from the mode itself (`SystemStatus`), that is for what a user chose for themselves and nothing else depends on, **never for anything that decides access** (`SavedWhileReadOnlyTests` has the list).
- `AddApplicationDbContext` and `UseApplicationDbProvider` check the mode by default. The provider libraries turn that off (`checkSystemMode: false`), so the DbUpdater works in every mode.

## Requests

- `SystemModeMiddleware` (Api) reads the mode for every request of someone with a valid token (not cached), adds it to every answer (the header `System-Mode`), and refuses everything while the system is down. It skips endpoints with `AllowAnonymous` (e.g. the health checks).
- Keep it between authentication and authorization, because the database can be unavailable then.
- Only the two actions of the status have `[AllowWhileDown]`. Give it to nothing else, unless it has to work for everyone while the system is down.
- With the setting on down the mode is known without the database, and the readiness check is healthy without looking at it.

What the frontend does with the mode is in `src/web/CLAUDE.md`.
