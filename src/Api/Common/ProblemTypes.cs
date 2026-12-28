using Desic.Application.Authorization;
using Desic.Application.Common;
using Desic.Application.Users.Current;

namespace Desic.Api.Common;

// problem type values clients can rely on to tell responses with the same status code apart, so never change one
// the general text of the OpenAPI document (OpenApiGeneralInformation) explains each of them to callers
internal static class ProblemTypes
{
    internal const string AlreadyRegistered = "urn:problem-type:already-registered";
    internal const string ChangedConcurrently = "urn:problem-type:changed-concurrently"; // the client can send the same request again
    internal const string Down = "urn:problem-type:down"; // 503
    internal const string EntityTypeNotFound = "urn:problem-type:entity-type-not-found";
    internal const string LabelNotFound = "urn:problem-type:label-not-found";
    internal const string LastAdministrator = "urn:problem-type:last-administrator";
    internal const string PermissionNotFound = "urn:problem-type:permission-not-found";
    internal const string PermissionRequired = "urn:problem-type:permission-required";
    internal const string PersonHasUser = "urn:problem-type:person-has-user";
    internal const string PersonNotFound = "urn:problem-type:person-not-found";
    internal const string ProcessNotFound = "urn:problem-type:process-not-found";
    internal const string ReadOnly = "urn:problem-type:read-only";
    internal const string RoleInUse = "urn:problem-type:role-in-use";
    internal const string RoleNameExists = "urn:problem-type:role-name-exists";
    internal const string RoleNotFound = "urn:problem-type:role-not-found";
    internal const string SystemRole = "urn:problem-type:system-role";
    internal const string UserNotActive = "urn:problem-type:user-not-active";
    internal const string UserNotFound = "urn:problem-type:user-not-found";
    internal const string UserNotRegistered = "urn:problem-type:user-not-registered"; // the client can register using POST /v1/me
    internal const string UsernameExists = "urn:problem-type:username-exists";

    // null: the default for the status code
    internal static string? Get(Error error) => error switch
    {
        ConflictError conflict => Get(conflict.Reason),
        NotFoundError notFound => Get(notFound.Item),
        PermissionRequiredError => PermissionRequired,
        UserNotActiveError => UserNotActive,
        _ => null,
    };

    private static string Get(ConflictReason reason) => reason switch
    {
        ConflictReason.AlreadyRegistered => AlreadyRegistered,
        ConflictReason.ChangedConcurrently => ChangedConcurrently,
        ConflictReason.LastAdministrator => LastAdministrator,
        ConflictReason.PersonHasUser => PersonHasUser,
        ConflictReason.RoleInUse => RoleInUse,
        ConflictReason.RoleNameExists => RoleNameExists,
        ConflictReason.SystemRole => SystemRole,
        ConflictReason.UsernameExists => UsernameExists,
        _ => throw new ArgumentOutOfRangeException(nameof(reason), reason, "This reason has no problem type"),
    };

    private static string Get(NotFoundItem item) => item switch
    {
        NotFoundItem.EntityType => EntityTypeNotFound,
        NotFoundItem.Label => LabelNotFound,
        NotFoundItem.Permission => PermissionNotFound,
        NotFoundItem.Person => PersonNotFound,
        NotFoundItem.Process => ProcessNotFound,
        NotFoundItem.Role => RoleNotFound,
        NotFoundItem.User => UserNotFound,
        _ => throw new ArgumentOutOfRangeException(nameof(item), item, "This item has no problem type"),
    };
}
