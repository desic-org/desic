# Authentication

Access tokens (JWT) are issued by an external identity provider (e.g. Entra, Okta, Auth0, Keycloak) and only validated by this API. Every endpoint requires a valid token of a registered user, and most also a permission (see [Permissions](users-and-permissions.md#permissions)). The exceptions are registering itself and the suggestion of a username for it, which only require a valid token, and endpoints that explicitly allow anonymous access (e.g. the health checks). The provider is configured under `Authentication:Schemes:Bearer`, and outside of development the API will not start without it:

| Setting         | Value                                                                                                    |
|-----------------|----------------------------------------------------------------------------------------------------------|
| `Authority`     | base URL of the identity provider, used to retrieve its issuer name and signing keys                     |
| `ValidAudience` | identifier of this API at the identity provider, so tokens issued for other applications are not accepted |

For example as environment variables: `Authentication__Schemes__Bearer__Authority` and `Authentication__Schemes__Bearer__ValidAudience`. See [development.md](development.md#access-tokens) for creating tokens during development.

## Subject Claim

The subject is read from the `sub` claim, which can be changed with `Authentication:SubjectClaimType`. Use `oid` for Entra because its `sub` differs per app registration. Don't change this once users are registered, otherwise their logins no longer match.

## Profile Claims

The values about the person (name, locale, email address, ...) are read from the access token's claims. The claim names can be changed with `Authentication:ProfileClaimTypes:<Key>`; an empty value turns that claim off. All claims are optional, and a value that is empty, too long or has an invalid format is ignored. Spaces, `-`, `(`, `)` and `.` are first removed from a phone number; one with `(0)` is ignored, because it depends on the country whether that 0 belongs to the number.

| Key                   | Default                 |
|-----------------------|-------------------------|
| `DisplayName`         | `name`                  |
| `GivenName`           | `given_name`            |
| `FamilyName`          | `family_name`           |
| `Locale`              | `locale`                |
| `TimeZone`            | `zoneinfo`              |
| `Email`               | `email`                 |
| `EmailVerified`       | `email_verified`        |
| `PhoneNumber`         | `phone_number`          |
| `PhoneNumberVerified` | `phone_number_verified` |
| `PreferredUsername`   | `preferred_username`    |

The token's `iat` claim (not configurable) tells which of two tokens of one login is the newer. For example, Entra sends the locale in `xms_pl`: set `Authentication:ProfileClaimTypes:Locale` to `xms_pl`.

`PreferredUsername` is different from the others: it isn't a value of the person, and never saved. It is only used to suggest a username to someone who registers (see [Users](users-and-permissions.md#users)), and never to find a login or a user, because it isn't unique and can change. Without a usable one, the suggestion comes from the email address or the name. Not every identity provider adds it to its access tokens. Entra only does this in v2.0 tokens, with the scope `profile`.

When registering, the `locale` and `timeZone` of the request fill in what the token doesn't have. They get the same checks as a claim: the format, but not whether they are in the lists, because a browser can report an old name such as `Asia/Calcutta`. An invalid one is ignored. They are the user's own values, so the user can change them, and a later token that has the value replaces it.

Map `EmailVerified` and `PhoneNumberVerified` only to a claim that means the user proved control of that exact address or number. A value counts as verified only when the claim is `true`, as a boolean or as text in any case (`"true"`, `"True"`); anything else, or no claim, is unverified. The same when the token has more than one value for the email address or phone number claim, or for its verified claim: the first value is stored, unverified. Never use Entra's `xms_edov`: it says the domain owner was verified, not the user. Leave both empty for Entra. When several issuers are trusted, they must all give these claims the same meaning.

A login's values are applied once, and after that only when that login's own claims change in a strictly newer token: the token's `iat` must be later than the stored one. A token with the same claims, an older token, or one issued in the same second never changes anything, so two tokens of one login with different values don't replace each other on every request. A token without a usable `iat` (missing, not a plain number, or in the future) is only applied when that login never applied a profile; the identity provider must send `iat` (RFC 9068 requires it in JWT access tokens), or a login whose values change can't refresh them. A login that never applied a profile and sends no profile claims at all changes nothing.

A value that is present is set and then belongs to the identity provider; a claim that disappears releases its value to the user (an email address or phone number is kept, unverified), also when the client asked for fewer scopes, so the token carries fewer claims. A changed email address or phone number replaces the old row (soft deleted). Each login keeps its own state, so switching between two logins changes nothing while their claims stay the same. When the logins send different values, the values of the login whose claims were applied last stay. A login that stops sending a value releases it, even if the user's other login set it, and the other login sets it again only after its own claims change. A failure while refreshing is logged and never blocks the request.
