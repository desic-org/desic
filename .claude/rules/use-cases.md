---
paths:
  - "src/Application/**/*.cs"
  - "test/Application.Tests.*/**/*.cs"
---

# Use Cases (Application)

`docs/new-entity.md` (Entity Use Cases) has examples of all of this.

## Slices

- One folder per use case (e.g. `Users/Create/`, `Iso3166Countries/List/`), with a `*Request`, `*RequestHandler`, `*Result` and `*RequestValidator`, plus a model `*Validator` where there is a model, and a model class.
- Requests, and what they carry (pagination, filters, ordering, input models), are immutable `sealed record`s with `init` properties and no request base classes.
- Models are suffixed `Model` (`UserModel`), so they don't clash with the entity (`User`). The Api removes the suffix from the names in the OpenAPI document (`OpenApiSchemaReferenceIds`).
- A `///` on a request or model gets published in the OpenAPI document, a `//` doesn't. When a use case changes, also check the `///` of its action and models (`.claude/rules/api.md`).

## Mediator (DispatchR)

DispatchR, not MediatR (which was removed, don't bring it back). Only for use cases, registered once by `AddApplication`: seeding and creating the database use plain injected services.

- Requests implement `IRequest<TRequest, TResponse>`, where `TResponse` is the **full** return type: `IRequest<CreateUserRequest, Task<Result<CreateUserResult>>>`.
- Handlers implement `IRequestHandler<TRequest, Task<Result<...>>>` with `Handle(TRequest request, CancellationToken ct)`.
- Pipeline behaviors (`Common/Behaviors/`: `LoggingBehavior`, `ValidationBehavior`) implement `IPipelineBehavior<TRequest, Task<TResponse>>` and call the next one with their property `NextPipeline`, not with a `next` delegate. `options.PipelineOrder` in `DependencyInjection.cs` sets their order.
- Behaviors must stay fully generic over `TResponse`: DispatchR closes every behavior it finds for every request, so one that is constrained to `Task<Result<T>>` makes `AddDispatchR` throw.
- Requests with a non-generic `Task` as response get no behaviors.

## Results

- Return a `Result<T>` instead of throwing for a failure that is expected: an `Error` or the value. With nothing to return use `Result<Success>`.
- A `ConflictError` states its reason (`ConflictReason`) and a `NotFoundError` what wasn't found (`NotFoundItem`). `ProblemTypes` (Api) gives each one a problem type, so callers never need the message to tell them apart.

## Validation

- FluentValidation only. No DataAnnotations on requests, except the `[Range]` of the `Pagination` query parameters.
- `ValidationBehavior` runs every `IValidator<TRequest>` before the handler and returns a `ValidationError`, so handlers don't validate. Give each request that needs it a `*RequestValidator : AbstractValidator<*Request>`.
- Reuse a model validator with `RuleFor(x => x.Model).SetValidator(new ...Validator()).OverridePropertyName(string.Empty)`, so the keys of the errors match the body (`Username`, not `Model.Username`).
- Patterns must also be valid in JavaScript, because `OpenApiValidationRules` puts them in the OpenAPI document and the frontend uses them.

## Lists

- Each table with soft delete starts with a choice about deleted records, see `.claude/rules/authorization.md` (Deleted Records). Without one the query is refused.
- Handlers use the copy that `Pagination.Sanitize` returns, and never change the request.
- **Every list has a fixed order**, otherwise items can be repeated or missing between pages. `BaseOrderer` adds the id as the last order. An orderer of items without an id states something else that is unique (`Unique`). A list that the caller can't order ends its own `OrderBy` with something unique.
- When the items have an id, the filter and the orderer derive from the ones that fit the base class of the entity:

  | Entity | Filter | Orderer |
  |---|---|---|
  | `BaseEntity` | `BaseFilter` (`Id`) | `BaseOrderer` |
  | `CreatableEntity`, `ModifiableEntity` | `CreatableFilter`, `ModifiableFilter`: also when and by whom | `CreatableOrderer`, `ModifiableOrderer` |
  | `SoftDeletableEntity` | `SoftDeletableFilter`: also when and by whom deleted, and the option `Deleted` (`WithDeleted`, see `.claude/rules/authorization.md`) | `SoftDeletableOrderer` |

- When nothing in the api or the site can delete the items (labels, processes, countries), use the ones for a `ModifiableEntity`, although the entity is a `SoftDeletableEntity`.
- `ApplyFilter` starts with `ApplyCommonFilters`, and the request validator uses the validator with the name of the filter, e.g. `SoftDeletableFilterValidator`.
- The orderer passes its base class the values of its own enum for `Id`, `CreatedOn`, `ModifiedOn` and `DeletedOn`.
- Filters that search (`...Contains`) use `WhereContains`, which ignores capitals on every database. Compare exact values with `==`, never with `ToLower()`.
- Give the text of such a filter a maximum length in the validator, that of the longest value. Otherwise a very long text is a 500 with SQL Server.
- `GetMatchGroup` is for an order that puts the best matches first (`NameMatch` of the roles).
- Only make ids or other values constants in a query (`EF.Constant`) when they were looked up first, as `ListUsersRequestHandler` does for `RoleId`: SQL Server keeps a plan for each one.
