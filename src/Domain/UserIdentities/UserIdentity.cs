using Desic.Domain.Common.Entities;
using Desic.Domain.Common.Interfaces;
using Desic.Domain.EntityTypes;

namespace Desic.Domain.UserIdentities;

// links a login at an external identity provider to a user; a user can have more than one, but each (issuer, subject) pair belongs to a single user
// both values come from a validated token and are compared exactly (case-sensitive); never link by email or name since those can change or be unverified
public class UserIdentity : CreatableEntity, IStaticEntityType
{
    public static SystemEntityType ClassEntityType => SystemEntityTypes.UserIdentity;
    public override SystemEntityType SystemEntityType => ClassEntityType;

    public required string Issuer { get; set; } // the identity provider ("iss" claim)
    public required string Subject { get; set; } // the provider's permanent id for the login (usually the "sub" claim)
    public Guid UserId { get; set; }

    // the only values of an identity that change: the profile last applied for this login (a hash of its normalized values) and its token's "iat" (UTC);
    // null while no profile has been applied
    public string? ProfileHash { get; set; }
    public DateTime? ProfileTokenIssuedOn { get; set; }

    public const int MaxLengthProfileHash = 44; // base64 of a SHA-256 hash
    public const int MaxLengthIssuer = 255;
    public const int MaxLengthSubject = 255; // maximum length of "sub" per the OpenID Connect specification
}
