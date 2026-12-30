---
paths:
  - "src/Api/Program.cs"
  - "src/Api/appsettings*.json"
  - "src/Api/Common/{AuthenticationExtensions,RegisteredUserAuthorization,CurrentUserAccessor,ProblemTypes}.cs"
  - "src/Api/Common/ExternalIdentity*.cs"
  - "src/Api/Controllers/V1/Me*.cs"
  - "src/Application/Users/{Register,Current,SuggestUsername}/**/*.cs"
  - "src/Application/People/{IdentityProvider,SyncFromLogin}/**/*.cs"
  - "src/Domain/UserIdentities/**/*.cs"
  - "src/AppHost/**/*"
  - "tools/create-dev-token.ps1"
  - "test/**/{Register,Current,SuggestUsername,IdentityProvider,SyncFromLogin,UserIdentities}/**/*.cs"
  - "test/**/*{Authentication,ExternalIdentity,RegisteredUser,TestTokens}*.cs"
---

# Authentication

Settings and behavior are described in `docs/authentication.md`, access tokens and Keycloak during development in `docs/development.md`.

## Tokens

- The Api only validates access tokens (JWT) of an external identity provider, with plain `JwtBearer` and no vendor SDK. The framework binds the settings from `Authentication:Schemes:Bearer` (`Authority` and `ValidAudience`), and the Api doesn't start without an audience and an authority or issuer.
- There is deliberately no switch to turn authentication off. Don't add one.
- The fallback and default policies require a valid token of a registered, active user everywhere (`RegisteredUserAuthorization.cs`), so an endpoint without any attribute is protected too. Named policies replace these, so they must include `RegisteredUserRequirement`.
- `AllowAnonymous` opts out. Now only the health checks and the OpenAPI document in development have it.
- Functional tests run the real validation, with tokens of `TestTokens`. Their clients are signed in as `TestUsers.User01Active` (an administrator), unless `TestWebAppDependencyTests` gets `authenticated: false`.
- Keycloak (`DevelopmentKeycloak.cs`, `Keycloak/desic-realm.json`) is only for development and must never be deployed. The AppHost sets it as the `Authority` of the Api, next to the tokens of `tools/create-dev-token.ps1`.
- Never put a secret in source control, also not one for development. The password of Keycloak's users and the client secret of the BFF are generated Aspire parameters, which reach the realm file through environment variables.

## Logins and Users

- A login is linked to a `User` by the issuer and subject of the token (`UserIdentity`), **never by email address or username**.
- `POST /v1/me` (`Users/Register/`) creates the user and the link. The controller gets the `ExternalIdentity` from `IExternalIdentityReader` (claim: `Authentication:SubjectClaimType`, default `sub`).
- `GET /v1/me/username-suggestion` (`Users/SuggestUsername/`) suggests a username from the token (claim: `ProfileClaimTypes:PreferredUsername`, else the email address or the name). It uses no database, and must never tell anything about other users, so also not whether the name is taken. The claim is never saved and never identifies a login. It isn't in `IdentityProviderProfile`, because the hash of that decides when values are saved again.
- `RegisterUser` is separate from `CreateUser` on purpose, so that nobody can give themselves a property that only administrators may set.
- Every request looks up the linked user (`GetCurrentUserRequest`, not cached) and stores it in the scoped `CurrentUserAccessor`, the `ICurrentActor` of the Api. That class must not depend on the DbContext, which depends on it through the interceptor.
- A 403 has a problem type (`ProblemTypes`): not registered, not active, permission required, or read-only. Only a token that doesn't say who the user is gives a 403 without one of these.

## Profile Claims

- The claims (name, locale, time zone, email address, phone number; `IExternalIdentityReader.ReadProfile`) fill the person on registration. The locale and time zone of the browser, which `RegisterUser` also carries, fill in what the token doesn't have. They are the user's own values and not part of the hash, and an invalid one is ignored.
- `UserIdentity.ProfileHash` and `ProfileTokenIssuedOn` record which profile was applied last for that login, and the `iat` of its token.
- `RegisteredUserAuthorizationHandler` only sends `SyncPersonFromLoginRequest` when all of this is true, so other requests read and write nothing extra:
  - the mode of the system is normal
  - the profile has another hash
  - the token is strictly newer. One without a usable `iat` only counts when the login never applied a profile
  - the login applied a profile before, or sends at least one value
- The sync reads the person **before** the login, and gives the person a new version whenever it saves the profile state of the login, also when no value changed. So an older token whose sync read both rows earlier fails on the version and can't overwrite a newer one. This makes the ETag of the person outdated once per changed profile.
- A sync that fails is logged and never changes the outcome of the request: the requirements are checked after it. Only a cancellation propagates (`OperationCanceledException`, or any exception once the request is cancelled, because SqlClient sometimes reports a cancelled query as a `SqlException`).
