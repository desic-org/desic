# Quickstart - Development

## Initial Setup

### Required Tools
The [.NET 10 SDK](https://dotnet.microsoft.com/download/dotnet/10.0) is required. [global.json](../global.json) makes sure that a newer major or minor version isn't used instead if one is installed as well.

While it is recommended to install both of the following, at least one will be needed to set up the database for development and testing:
- [Docker desktop](https://www.docker.com/products/docker-desktop/)
  - required to utilize the aspire functionality
  - currently configured as a default dependency for integration/functional test projects
- Locally running sql server such as [LocalDB](https://learn.microsoft.com/en-us/sql/database-engine/configure-windows/sql-server-express-localdb) or [Sql Server Express](https://www.microsoft.com/en-us/sql-server/sql-server-downloads)
  - LocalDB (with default service name `MSSQLLocalDB`) is currently configured as default when individual projects (e.g. [Api](../src/Api), [Infrastructure.Tools.DbUpdater](../src/Infrastructure.Tools.DbUpdater)) are launched

[Node.js](https://nodejs.org) (LTS, currently 26.x) is also required for the [web](../src/web) frontend project, which the AppHost starts via `npm`.

The [AppHost](../src/AppHost) project uses Aspire 17+, which supplies the dashboard and orchestrator (DCP) from the Aspire CLI bundle rather than from NuGet packages. No manual install is needed: the first build of the AppHost uses the matching `Aspire.Cli` NuGet package to extract the bundle to `%USERPROFILE%\.aspire`. Optionally, install the [Aspire CLI](https://get.aspire.dev) to use `aspire` commands (e.g. `aspire run`, `aspire describe`, `aspire logs`) directly.

### Secrets
No secrets are stored in the repository, not even for development.

**Aspire:** nothing to set up. The [AppHost](../src/AppHost) generates the passwords it needs the first time it starts and passes them to the other projects. They are shown as parameters in the Aspire dashboard and stored in `.aspire/secrets` in your user folder.

**Tests, and projects started without Aspire:** these read the `SqlServer` database passwords from the [User Secrets](https://learn.microsoft.com/en-us/aspnet/core/security/app-secrets) that all projects except the BFF share. Create them once:

```powershell
./tools/create-user-secrets.ps1
```

The id of these user secrets is `SharedUserSecretsId` in [Directory.Build.props](../Directory.Build.props). A solution of your own needs another one, otherwise both share their secrets, see [Replace the Name](using-this-template.md#2-replace-the-name).

Never put a complete `ConnectionStrings:SqlServer` in the user secrets. Each project has its own connection string with that name, and this one would replace all of them. The tests would even use it as the address of the server where they create their databases.

Passwords that already exist are kept. Use `-Force` to replace them, and then run the DbUpdater if you have a `Desic` database on LocalDB: it gives the users their new passwords.

## Running The Application

- (Recommended) Aspire - start the [AppHost](../src/AppHost) startup project using the `https` launch profile
  -  this project has support for starting up all necessary dependencies in the correct order and waiting for each one to be ready
- Individual projects (e.g. [Api](../src/Api), [Infrastructure.Tools.DbUpdater](../src/Infrastructure.Tools.DbUpdater)) can also be launched, but this requires that their dependencies are started and ready. For example the Api depends on the database service being available and the application database on that server existing, online, initialized, migrated, and seeded properly.
- Once the application is running, the `.http` files can send requests to the api, see below

### Sending Requests
The `.http` files are next to the controllers, one for each first part of an address: [Users.http](../src/Api/Controllers/V1/Users.http) has all requests for `/v1/users`, also those of `UserAccessController`. There is also [Health.http](../src/Api/HealthChecks/Health.http) for the health checks. They are made for Visual Studio, see its [documentation](https://learn.microsoft.com/en-us/aspnet/core/test/http-files).

- Choose the environment in the top right the first time that you open a file (`dev-https` when running with Aspire). The environments are in [http-client.env.json](../src/Api/http-client.env.json).
- Most endpoints need an [access token](#access-tokens).
- The heading of a request says what to expect:
  - `Expect 409: ...` fails on purpose, with this status. Every other request should succeed when those of a file are sent from top to bottom.
  - `Needs test data: ...` uses records that are only seeded in development.
- A variable such as `{{createUser.response.body.$.id}}` uses the response of the request with that name, so send that one first. This only works within one file.
- A request with `If-Match` gives a 412 when it is sent again after it changed something, since the item then has [another version](../src/Api/README.md#preventing-lost-updates).

Start a file with the `###` of its first request. With only comments above it, Visual Studio doesn't show `Send request` for that one.

### Visual Studio Pauses On A Cancelled Request
While debugging, Visual Studio can pause in the code of the api on a `TaskCanceledException` or `OperationCanceledException` that is "user-unhandled", usually just after a page of the frontend was opened. This is harmless: choose Continue (F5).

The frontend cancels requests it no longer needs, which also cancels the api's database query. During development this happens a lot, because React's [StrictMode](https://react.dev/reference/react/StrictMode) runs every effect twice: each request of a page that opens is sent, cancelled and sent again. ASP.NET Core handles the exception, but Visual Studio [pauses](https://devblogs.microsoft.com/visualstudio/break-for-async-user-unhandled-exceptions-in-the-visual-studio-debugger/) because it passes through our code first.

To stop the pauses, do one of these:
- When it pauses, clear the checkbox `Break when this exception type is user-unhandled` in the popup. Do this once for each of the two types.
- Open `Debug > Windows > Exception Settings`, search for the type, right-click it and choose `Continue When Unhandled in User Code` (only available while `Just My Code` is on). If the type isn't in the list, add it to `Common Language Runtime Exceptions` with the plus sign and clear its checkbox, otherwise Visual Studio pauses every time it is thrown.
- Start without debugging (Ctrl+F5) if you don't need breakpoints.

Visual Studio stores this setting per solution in the `.vs` folder, which is not in source control, so everyone has to do it once. It also applies to cancellations with another cause, e.g. a timeout. Don't remove `StrictMode` or the cancelling of requests because of this.

With SQL Server a cancelled query occasionally causes another exception: a `SqlException` with `Operation cancelled by user`, or an `InvalidOperationException` with that `SqlException` as its inner exception and a message that suggests `EnableRetryOnFailure`. This is just as harmless: choose Continue, and ignore the suggestion. The api logs it as a cancelled request, not as an error. Don't turn off the pauses for these two types, because they can also be caused by actual errors.

### Access Tokens
All endpoints except the health checks (and the OpenAPI document and Swagger UI, which only exist in development) require an access token. No identity provider is needed locally, the .NET SDK can create tokens that only your machine accepts:

```powershell
./tools/create-dev-token.ps1
```

1. Run the script above. It outputs a token (valid for 3 months) and stores it in your user secrets. Restart the api after creating the first token, since the signing key is stored there as well.
2. That's all for the default name (`dev`): in development the DbUpdater registers it as an administrator with the username `developer` (see its [readme](../src/Infrastructure.Tools.DbUpdater/README.md#first-administrator)).

The [.http files](#sending-requests) read the token from your user secrets (Visual Studio). In Swagger UI click `Authorize` and paste it. Other clients send it in the `Authorization` request header as `Bearer <token>`. The api reads the person's values from the token's claims (`name`, `given_name`, `family_name`, `locale`, `zoneinfo`, `email`, `email_verified`, `phone_number`, `phone_number_verified`), and suggests a username from `preferred_username`; the default token has none. Add some with `-Claim`, which a user registered with that token gets as profile values: `./tools/create-dev-token.ps1 -Name dev2 -Claim "name=Dev Eloper","email=dev@desic.test","email_verified=true"`. To test with another user, create a token with a different name (e.g. `-Name dev2`) and register it once per database: run the request `register a login` in [Me.http](../src/Api/Controllers/V1/Me.http), or `POST /v1/me` in Swagger UI. A newly registered user has no permissions, so give it the [permissions or roles](users-and-permissions.md#permissions) to test with using the default user. When using Aspire with `SqlServer` the database is recreated every time the AppHost starts, so this is needed each time.

### Keycloak
In development the AppHost also starts [Keycloak](https://www.keycloak.org), a local identity provider (needs Docker). It is used to sign in with a browser through the [BFF](../src/Bff/README.md). The api accepts its tokens as well as the ones created by the script above. These users are predefined in [desic-realm.json](../src/AppHost/Keycloak/desic-realm.json):

| Username    | In the api                                                                   |
|-------------|------------------------------------------------------------------------------|
| `developer` | the same administrator as the default token of the script above              |
| `newuser`   | not registered yet, to test registration and a user without any permissions  |

Their names and email addresses are in the access tokens Keycloak issues, so the api uses them as the profile values: when the user registers, and for `developer` (seeded, so it never registers) with its first request. Both have the same password: the value of the `keycloak-users-password` parameter in the Aspire dashboard. It is generated the first time the AppHost starts and then stays the same, so your browser can remember it. Aspire stores it outside of the repository, in `.aspire/secrets` in your user folder.

- Open the application at https://localhost:7077 (the `bff` resource), not with the address of the Vite dev server.
- https://localhost:8443/realms/desic/account shows the login's own account page. The `keycloak` resource in the Aspire dashboard links to the admin console (username `admin`, the password is the `keycloak-password` parameter).
- Keycloak is recreated every time the AppHost starts, so change the json file to keep a change.
- `developer` is only linked to the administrator when that user is created. The `Sqlite` database is kept between runs, so delete it (`desic.db` in your temp folder) if it was created before Keycloak was added.
- The port is part of what identifies a login, so it's always the same (`8443`). Only the [end-to-end tests](../src/web/e2e/README.md) use another one, with a new database.
- The api doesn't wait for Keycloak. While Keycloak is starting or can't run, requests with a token of the script above work but can take a few seconds.

See [Authentication](authentication.md) to use an actual identity provider.

## Working In Several Checkouts
You can work in several checkouts of the repository on the same computer, e.g. with [git worktrees](https://git-scm.com/docs/git-worktree). This is what can run at the same time:

|                                                        | At the same time                                            |
|--------------------------------------------------------|-------------------------------------------------------------|
| `dotnet test`                                          | yes, each run has its own databases                         |
| `npm test`                                             | yes                                                         |
| [End-to-end tests](../src/web/e2e/README.md) | yes, one run per checkout, also while an AppHost is running |
| AppHost                                                | no, only one, because its ports are always the same         |

How many runs are possible depends mostly on the memory. With 32 GB and 8 threads, three runs of `dotnet test` pass at the same time, and two of the end-to-end tests. Each of them takes longer than a single run.

LocalDB needs less memory for `dotnet test` than the SQL Server containers, which are the default. To use it in all checkouts on your computer:

```powershell
dotnet user-secrets set "DbProviders:SqlServer:UseContainer" false --project src/Api
```

Use `dotnet user-secrets remove "DbProviders:SqlServer:UseContainer" --project src/Api` to go back to containers.

All checkouts share these:
- The user secrets, so create the [passwords](#secrets) only once.
- The development databases that are kept: `desic.db` in your temp folder (`Sqlite`), and `Desic` on LocalDB. When the migrations of two checkouts differ, the database of one doesn't fit the other.
- LocalDB itself. [clean-localdb.cmd](../tools/localdb/clean-localdb.cmd) drops all of its databases, also those of tests that are running in another checkout.

## Updating Packages
The versions of all NuGet packages are in [Directory.Packages.props](../Directory.Packages.props), and those of the npm packages in `src/web`. Only use versions with long-term support (LTS): the packages of Microsoft that belong to .NET stay on 10.x, and Node.js on an even version.

To see what can be updated within the same major version, and which packages have a known vulnerability, also those that other packages bring along:

```powershell
foreach ($project in git ls-files "*.csproj") {
    dotnet list $project package --outdated --highest-minor
    dotnet list $project package --vulnerable --include-transitive
}
```

Do this for each project as above, and not for `Desic.slnx`: that stops with an error at the frontend, and never gets to the tests. Without `--highest-minor` it shows the newest version of all, which for many packages is one for .NET 11. `Aspire.Hosting.Keycloak` only exists as a preview, so it is always listed ("Not found at the sources"): give it the version that belongs to the other Aspire packages.

For the frontend use `npm outdated` and `npm audit` in `src/web`. New versions can only be installed after 7 days, see its [readme](../src/web/README.md#packages).

These stay behind on purpose:

| Package | Stays on | Until |
|---|---|---|
| `Microsoft.*` that belong to .NET (ASP.NET Core, EF Core, Extensions), `EntityFrameworkCore.Exceptions.*`, `Moq.EntityFrameworkCore` | 10.x | .NET 12, the next version with long-term support |
| `typescript` | 6.0.x | `typescript-eslint` supports version 7 |

Two packages have a version in `Directory.Packages.props` although no project uses them directly, because the version that other packages ask for has a vulnerability. The comment above each one says when it can go.

Update a few packages that belong together at a time, and run all tests after each group. Then it is easy to see which one caused a problem.

## Adding A New Entity
See the dedicated guide [here](new-entity.md).
