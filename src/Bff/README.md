# BFF Project

The backend-for-frontend (BFF) is the only address the browser uses. It signs users in at the identity provider and keeps their tokens in an encrypted cookie that scripts can't read, so a malicious script in the frontend can't steal them. The [Api](../Api/README.md) doesn't know about any of this: it only receives access tokens.

| Request                      | Effect                                                                                                         |
|------------------------------|----------------------------------------------------------------------------------------------------------------|
| `GET /bff/login?returnUrl=`  | signs in at the identity provider, then returns to `returnUrl` (a path, default `/`), or to `/?signin=failed`     |
| `POST /bff/logout`           | signs out here and at the identity provider, then returns to `/`                                                 |
| `/api/...`                   | forwarded to the api with the user's access token, e.g. `/api/v1/me`; 401 when not signed in                     |
| `/v1/healthz/live`, `/ready` | health checks of the BFF itself                                                                                  |
| anything else                | the frontend: the built files in `wwwroot`, or the Vite dev server if `Frontend:Address` is set (development)    |

Login and logout continue at the identity provider, so the browser has to navigate to them: use a link for login and a form for logout, not `fetch`. To find out who is signed in, use `/api/v1/me`.

Requests that can change something are only accepted from the frontend itself (see [CrossSiteRequestProtection.cs](CrossSiteRequestProtection.cs)). Browsers state this on their own, other clients should use the api directly.

Every response has security headers (see [SecurityHeaders.cs](SecurityHeaders.cs)). Their Content-Security-Policy only allows scripts, styles, fonts, requests, etc. from the BFF's own address, and no inline scripts. With the Vite dev server it does allow inline scripts and styles, because that adds some itself, so also try a new script with the built frontend. If the frontend needs something from another address (e.g. a font or a map), add that address there. The small script that sets the theme before the page is visible is a file of its own for the same reason ([theme.js](../web/public/theme.js)).

The frontend stores nothing in the browser itself, except the names of the theme and the main color that the user chose (`localStorage`), and nothing for the defaults. So a script that gets into the page anyway finds no tokens or personal data there.

Browsers don't store responses of `/api/...` (`Cache-Control: no-store`), since they can contain personal data. An endpoint of the api can allow it by sending its own `Cache-Control` header, e.g. `private, max-age=3600` for data that rarely changes.

The scripts and styles of the built frontend (`/assets`) are compressed with gzip, which makes them less than a third of the size. Responses of `/api/...` are never compressed, because the size of a compressed response can reveal secrets in it (see [BREACH](https://breachattack.com)). The BFF also removes `Accept-Encoding` from the requests it forwards to the api, so that the api doesn't compress them either.

## Configuration

| Setting                                              | Value                                                                                                   |
|------------------------------------------------------|---------------------------------------------------------------------------------------------------------|
| `Api:Address`                                        | base URL of the api                                                                                     |
| `Authentication:Schemes:OpenIdConnect:Authority`     | base URL of the identity provider, the same one as for the api                                          |
| `Authentication:Schemes:OpenIdConnect:ClientId`      | this application at the identity provider                                                               |
| `Authentication:Schemes:OpenIdConnect:ClientSecret`  | its secret                                                                                              |
| `Authentication:Schemes:OpenIdConnect:Scope`         | optional list that replaces the default (`openid`, `profile`)                                           |
| `Frontend:Address`                                   | development only: base URL of the Vite dev server                                                       |

In development the AppHost sets these, using [Keycloak](../../docs/development.md#keycloak). For another identity provider:

- Register `https://<host>/signin-oidc` as the redirect URL and `https://<host>/signout-callback-oidc` as the one after signing out.
- The access token must be meant for the api (its `ValidAudience`). Depending on the provider this needs a scope of the api, or an extra parameter (e.g. `audience` for Auth0) that has to be added in [AuthenticationExtensions.cs](AuthenticationExtensions.cs) with `AdditionalAuthorizationParameters`.
- Access tokens are renewed with a refresh token. Most providers only issue one with the `offline_access` scope (Keycloak doesn't need it). Without one, users have to sign in again when the access token expires.

## Deployment

- The `bff` artifact of the [workflow](../../.github/workflows/build-test-publish.yml) contains the BFF with the built frontend in `wwwroot`. To create it locally: `npm run build` in `src/web`, `dotnet publish src/Bff`, then copy the contents of `src/web/dist` to `wwwroot` in the published folder. Start it from that folder.
- The [Dockerfile](Dockerfile) creates an image with the same content. Build it from the top-level solution directory with `docker build -f src/Bff/Dockerfile -t desic-bff .`. It listens on http port 8080 and has to run behind a reverse proxy that handles https.
- The cookie is encrypted with [Data Protection](https://learn.microsoft.com/en-us/aspnet/core/security/data-protection/configuration/overview) keys. Store them encrypted and shared between all instances, otherwise users are signed out by a restart or when another instance handles their request. In the container they are in `/home/app/.aspnet/DataProtection-Keys`: mount a volume there, shared by all instances and writable for the `app` user (id 1654). The files are not encrypted, and anyone who can read them can decrypt and forge the cookies, so restrict access to the volume.
- Behind a reverse proxy that handles https, set `ASPNETCORE_FORWARDEDHEADERS_ENABLED=true` and `HttpsRedirection:Enabled` to `false`, so the redirect URLs are correct (the container already does). The proxy has to send `X-Forwarded-Proto` and keep the original `Host` header.
- Anything that compresses responses in front of the BFF, or between the BFF and the api (e.g. a reverse proxy, IIS or Azure App Service), has to leave out the responses of the api. They must never be compressed, see above.
- Requests are not rate limited. The gateway or reverse proxy in front has to do that, see [rate limiting](../Api/README.md#rate-limiting).
- Outside of development, browsers are told to only use https for this host for the next 30 days (HSTS). This can be changed with `AddHsts`.
- Instances don't know about each other's token renewals. If the identity provider only accepts each refresh token once, send a user's requests to the same instance (sticky sessions).
- The tokens make the cookie large (about 6 KB with Keycloak). If that exceeds a limit, keep the sessions on the server with a `SessionStore` (`CookieAuthenticationOptions`).
