---
paths:
  - "src/Api/**/*"
  - "test/Api.Tests.*/**/*.cs"
---

# Api

## Controllers

- Controllers are thin: they build a request, call `_mediator.Send(...)`, and turn the result into an answer with `ToActionResult(result)` (200, or the matching problem response). `ToNoContentResult(result)` is for a `Result<Success>` (204), and `Create` builds its 201 itself.
- Every endpoint states who can call it, see `.claude/rules/authorization.md`.
- Paths are lowercase kebab-case (`/v1/entity-types`). `KebabCaseParameterTransformer` converts `[controller]`; write literal route segments that way yourself.
- `LowercaseUrls` also lowercases route values in generated urls, so don't generate links with case-sensitive values.
- Bodies are limited to 100 KB, unless an action sets its own limit.

- The `.http` files next to the controllers have a request for every endpoint, one file per first part of the address after `/v1` (so `Users.http` also has those of `UserAccessController`). When an endpoint changes, change its requests too. The headings and order are in `docs/new-entity.md` (Entity Use Cases).

## Dates in Addresses

- `UtcDateTimeModelBinder` reads every `DateTime` in an address and converts it to UTC. Use `DateTime` for such a parameter, not `DateTimeOffset`.
- It refuses any notation but `2026-12-09T15:05:00Z` (or with another offset) with a 400.

## ETag and If-Match

- The version of an item is only in the `ETag` header, not in the body: `[ReturnsETag]` (documents it) plus `HttpContext.AddResponseHeaderETag`.
- Changes require it in `If-Match`, read with `TryReadIfMatch`: missing is a 428; `*`, a list and anything else that isn't one of our ETags is a 400. Which changes need it is in `.claude/rules/saving.md`.

## OpenAPI Document

**The document is for developers of other systems who don't know this code. A `///` comment gets published (as is `[Description]`), a `//` comment is for developers of the api.** The rules for the texts are in `docs/new-entity.md` (OpenAPI Texts).

- When a use case changes, also check the `///` of its action and models, and the general text (`OpenApiGeneralInformation`). `OpenApiTests` fails when a text is missing, but no test notices one that is no longer true.
- After changing endpoints or models, run `OpenApiTests` (functional; fails once and updates `src/web/openapi.json`), then `npm run generate` in `src/web`.
- Actions only declare the errors that they return. `ApiControllerBase` declares 401 and 403 once, and `OpenApiProblemResponses` adds the ones that no action returns itself (400, 413, 415, and 503 while the system is down). It also gives each error the text that all actions share, unless the action has a `<response>` for it.
- Every 201 must send the headers `Location` and `Entity-Id`, because `OpenApiCreatedResponses` adds both to the document.
- Renaming a controller or action renames the method in generated clients (`OpenApiOperationIds`: `Users_Get`). Overloaded actions need an explicit route name.
- The text of a tag is the `[Description]` of its controller.
- Null values are left out of responses, so `OpenApiRequiredResponseProperties` marks only the non-nullable properties as required.
- The other `OpenApi*` classes in `Common/` each change one thing in the document; the comment above the class says what.
