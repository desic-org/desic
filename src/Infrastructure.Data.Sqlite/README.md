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

A process that was stopped while migrating can leave the row behind. [Delete it yourself](../../docs/migrations.md#sqlite-migrating-never-ends) in that case.

## dotnet format validation

An .editorconfig file in the Migrations folder containing the following should prevent the auto-generated code from being flagged by `dotnet format` as needing formatting changes.

```ini
[*]
generated_code = true
```
