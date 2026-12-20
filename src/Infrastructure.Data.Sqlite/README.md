# Sqlite Infrastructure Project

## Text comparison

**Searching** (the filters `...Contains`) ignores capitals, as with SQL Server: `åland` finds `Åland Islands`. Sqlite's own `lower()` only knows A to Z, so [SqliteLowerInterceptor](../Infrastructure.Data.Providers/SqliteLowerInterceptor.cs) replaces it with the one of .NET for each connection. Never use `lower()` in an index: another Sqlite tool has its own version and would damage it. `NOCASE` isn't replaced, for the same reason.

**Usernames and role names** ignore capitals (the collation `NOCASE`), so `Alice` and `alice` can't both exist. Sqlite only does this for A to Z: the roles `Ålesund` and `ålesund` can both exist, which SQL Server refuses. Usernames can't have such letters.

The remaining differences with SQL Server, which also affect the filters and ordering of the api:

- Capitals are sorted before all other letters: `Zambia` comes before `aruba`. Usernames and role names are the exception, because their collation also decides their order.
- Letters with accents are sorted after Z: `Åland Islands` is the last country instead of one of the first. This includes role names.
- SQL Server ignores spaces at the end of a text in an exact filter: `Name=Zambia` with a space behind it finds `Zambia` only there.
- SQL Server treats a few different characters as equal, such as `ß` and `ss`, and `æ` and `ae`. It ignores some newer symbols, so searching for only `₿` finds everything there.
- A few rare letters, such as the Turkish `İ`, have another lowercase in SQL Server: searching for `ibra` finds `İbrahim` there, and not with Sqlite. A search with such a letter only finds the text as typed there, except for role names: `İBRA` doesn't find the person `İbrahim`, and with Sqlite it does.

## Migrations lock

While migrating, EF Core keeps a row in the table `__EFMigrationsLock`, so that only one process migrates a database at a time. Another one waits until the row is gone, without a time limit.

**A bug in EF Core leaves that row behind when seeding fails** in a database that has no pending migrations, and every later migration then waits forever. EF Core adds the row before it starts a transaction. After an error it first deletes the row, inside of that transaction, and then rolls the transaction back, which brings the row back (`MigrateImplementationAsync` in [Migrator.cs](https://github.com/dotnet/efcore/blob/v10.0.16/src/EFCore.Relational/Migrations/Internal/Migrator.cs)). SQL Server has another kind of lock and doesn't have this problem.

Found with EF Core 10.0.16 in December 2026, when its `main` branch still did this, and no issue about exactly this was found. Issue [38958](https://github.com/dotnet/efcore/issues/38958) has the same symptom and is fixed for EF Core 12, but it has another cause (an error before the transaction starts), so that fix isn't enough.

The `DbUpdater` works around it: after a failure it deletes the row with [ReleaseMigrationsLockAsync](DatabaseFacadeExtensions.cs), and then reports the original error. The row can still remain after `dotnet ef database update` with seeding enabled, or when the process is stopped. [Delete it yourself](../../migrations.md#sqlite-migrating-never-ends) in that case.

**To see whether EF Core fixed it**, e.g. after an update: remove the call of `ReleaseMigrationsLockAsync` from [WorkerService.cs](../Infrastructure.Tools.DbUpdater/WorkerService.cs) and run the test `Run_SqliteAfterSeedingFailed_Succeeds`. If the bug is still there, the test fails after 2 minutes. If it passes, remove:

- the `try` and `catch` around `MigrateAsync` in `WorkerService.cs`, and the `using` that isn't needed anymore
- `DatabaseFacadeExtensions.cs`, and its test in `MigrationAndSeedingTests` with the `using` for it
- this section, except its first paragraph, and the mention of the bug in [migrations.md](../../migrations.md#sqlite-migrating-never-ends)
- the comment at the test, but keep the test itself

## dotnet format validation

An .editorconfig file in the Migrations folder containing the following should prevent the auto-generated code from being flagged by `dotnet format` as needing formatting changes.

```ini
[*]
generated_code = true
```
