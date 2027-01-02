# Deployment

What to deploy, in which order, and with which settings.

> **This template was never deployed.** The workflow tests the application, and starts the images with a new database, but without an identity provider or a proxy. Nobody tried these steps on a real server or in a cloud. They come from the code and the tests. Expect to find more, and try them on a test environment first.

It describes images and SQL Server. The workflow also stores the published files of the same three applications (`api`, `bff` and `dbupdater`), for a server without containers.

## The Parts

| Part | Image | Runs | Who has to reach it |
|---|---|---|---|
| [DbUpdater](../src/Infrastructure.Tools.DbUpdater/README.md) | [Dockerfile](../src/Infrastructure.Tools.DbUpdater/Dockerfile) | once for each deployment | nobody |
| [Api](../src/Api/README.md) | [Dockerfile](../src/Api/Dockerfile) | always | the Bff, and other systems that use the api |
| [Bff](../src/Bff/README.md), with the frontend | [Dockerfile](../src/Bff/Dockerfile) | always | browsers, through a reverse proxy |

Around them you need a database, an identity provider, and a reverse proxy or gateway that handles https and limits the number of requests.

Build the images from the top-level solution directory, e.g. `docker build -f src/Api/Dockerfile -t desic-api .`. The [workflow](../.github/workflows/build-test-publish.yml) builds and starts them too, but only to check them, and doesn't store them.

The AppHost and its Keycloak are only for development. Never deploy that Keycloak: its users are public, and one of them is an administrator.

## Before the First Deployment

- **The migrations.** Until now the migration `Initial` could be created again after a change. Once a database has it, every change needs a [new migration](migrations.md#create-a-migration), and the [previous version has to keep working](migrations.md#the-previous-version-has-to-keep-working) with it.
- **The database.** On your own server the DbUpdater can create it. In Azure you create it yourself, see [Azure SQL Database](../src/Infrastructure.Tools.DbUpdater/README.md#azure-sql-database).
- **The identity provider.** It needs the Api, whose identifier is the audience of the access tokens, and the Bff as a client, see [its configuration](../src/Bff/README.md#configuration). For Entra also set the [subject claim](authentication.md#subject-claim), because changing it later disconnects everyone from their login.
- **The first administrator.** Their login has to be in the settings of the DbUpdater, see [First administrator](../src/Infrastructure.Tools.DbUpdater/README.md#first-administrator). Without one nobody can give out permissions.

## Order

1. Make a backup of the database, unless it is new.
2. Run the DbUpdater, and wait until it ends. Only continue when its exit code is 0. Otherwise its log says why, and it can be started again.
3. Deploy the Api, and wait until `/v1/healthz/ready` answers with a 200.
4. Deploy the Bff.
5. Open the site and sign in. This is the only check that covers the identity provider, the proxy and the forwarding to the Api.

The older Api keeps running during step 2, which is why it has to work with the new migrations. When it can't, take the system down first, see [Maintenance](maintenance.md#steps-for-maintenance).

To go back, deploy the older Api and Bff. The older DbUpdater may run as well: it doesn't migrate or seed a database that is newer. When the older Api doesn't work with the new database, follow the [steps for undoing a release](maintenance.md#steps-for-undoing-a-release).

## Settings

As an environment variable, a setting has `__` instead of `:`, e.g. `Api__Address`. These are the ones that an application needs. The links have the optional ones.

**Api**

| Setting | Value | Secret |
|---|---|---|
| `ConnectionStrings:SqlServer` | the server, the database, and `User ID=api` | only with a password in it |
| `Databases:Application:SqlServer:Api:Password` | the password of the user `api`, unless the connection string signs in in another way | yes |
| `Authentication:Schemes:Bearer:Authority` | the address of the identity provider, see [Authentication](authentication.md) | no |
| `Authentication:Schemes:Bearer:ValidAudience` | the identifier of the Api at the identity provider | no |

**DbUpdater**

| Setting | Value | Secret |
|---|---|---|
| `ConnectionStrings:SqlServer` | the server, the database, and `User ID=migrations` | only with a password in it |
| `Databases:Application:SqlServer:Migrations:Password` | the password of the user `migrations` | yes |
| `Databases:Application:SqlServer:Api:Password` | the same one as for the Api, which this gives to the user `api` | yes |
| `Databases:Application:Seeding:Administrator:...` | the [first administrator](../src/Infrastructure.Tools.DbUpdater/README.md#first-administrator) | no |

It also needs the administrator of the database server, but only to create the database and the user `migrations`. So leave these settings out of later deployments. See [Connections](../src/Infrastructure.Tools.DbUpdater/README.md#connections).

**Bff**

| Setting | Value | Secret |
|---|---|---|
| `Api:Address` | the address of the Api, as the Bff reaches it | no |
| `Authentication:Schemes:OpenIdConnect:Authority` | the same identity provider as for the Api | no |
| `Authentication:Schemes:OpenIdConnect:ClientId` | the Bff at the identity provider | no |
| `Authentication:Schemes:OpenIdConnect:ClientSecret` | its secret | yes |

The Bff also needs a volume for the keys of its cookie, otherwise every deployment signs everyone out. That and more is in [its own list](../src/Bff/README.md#deployment).

Leave `ASPNETCORE_ENVIRONMENT` and `DOTNET_ENVIRONMENT` empty, or use a name of your own, but never `Development`: that makes the OpenAPI document public, shows the messages of unexpected errors to clients, and writes personal data to the logs.

Keep the secrets in the secret store of the platform, never in the repository or an image. The Api and the Bff don't start when a setting for signing in is missing, and no error or log shows a password or a complete connection string.

## Network

- **Only the proxy may reach the Bff.** Its image believes the headers that a proxy adds about the original request (`X-Forwarded-For` and `X-Forwarded-Proto`), whoever sends them ([ASP.NET Core](https://learn.microsoft.com/en-us/aspnet/core/host-and-deploy/proxy-load-balancer#forward-the-scheme-for-linux-and-non-iis-reverse-proxies)). Someone who can reach the container directly can pretend to have another address. So don't publish its port.
- **Https ends at the proxy.** Both images only listen to http, on port 8080, and don't redirect to https. The access tokens go from the Bff to the Api, so use https or a private network between them as well.
- **Limit the number of requests** in front of both, see [Rate Limiting](../src/Api/README.md#rate-limiting). Neither application does this itself.
- **Don't compress the answers of the Api** anywhere on the way, see the [readme of the Bff](../src/Bff/README.md#deployment).

## Health Checks

Both applications have these, without signing in:

| Address | Healthy when | Use it to |
|---|---|---|
| `/v1/healthz/live` | the application answers | restart it |
| `/v1/healthz/ready` | the Api: it has started and can reach the database. The Bff: the application answers | send requests to it |

So the Bff is also ready while the Api isn't. While the [setting of the mode](maintenance.md#the-setting) is on down, the Api is ready without looking at the database.

`/v1/healthz/report` of the Api also shows the build and the commit, e.g. to see which version runs. It is open to everyone who can reach the Api, so block it in the gateway when nobody outside may see that.

## Logs and Telemetry

All three write their log to the console.

The Api and the Bff also send logs, metrics and traces with OpenTelemetry when `OTEL_EXPORTER_OTLP_ENDPOINT` has the address of a collector. Set `OTEL_SERVICE_NAME` for each, otherwise it is hard to tell them apart. Each one also sends its version (`service.version`), which has the commit in it when the workflow built it. The other [settings of the exporter](https://opentelemetry.io/docs/specs/otel/protocol/exporter/) work as well, e.g. `OTEL_EXPORTER_OTLP_HEADERS` for a key. In development the AppHost sets all of this.

The exporter of Azure Monitor is prepared as a comment in [Extensions.cs](../src/ServiceDefaults/Extensions.cs), and needs a package.
