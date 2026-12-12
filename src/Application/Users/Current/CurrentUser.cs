using Desic.Domain.Common.Interfaces;
using Desic.Domain.EntityTypes;
using System.Globalization;
using System.Text;

namespace Desic.Application.Users.Current;

// the registered and active user making the request, with the permissions from their roles and the ones given to them directly
public sealed record CurrentUser(Guid Id, string Username, IReadOnlySet<string> Permissions) : IReadOnlyMinimalEntity, IReadOnlyNameable
{
    // only for rules about administrators themselves, everything else should check permissions
    public bool IsAdministrator { get; init; }

    public Guid PersonId { get; init; }

    // the login of the request, and the profile last applied for it (null while none was)
    public Guid LoginId { get; init; }
    public string? LoginProfileHash { get; init; }
    public DateTime? LoginProfileTokenIssuedOn { get; init; }

    public SystemEntityType SystemEntityType => SystemEntityTypes.User;
    string IReadOnlyNameable.Name => Username;

    // all permission checks should use this (permission: one of Domain.Authorization.Permissions)
    public bool HasPermission(string permission) => Permissions.Contains(permission);

    // the generated ToString with LoginProfileHash reduced to set or not set: the hash is an unsalted hash of personal data and this record is logged
    private bool PrintMembers(StringBuilder builder)
    {
        builder.Append(CultureInfo.InvariantCulture, $"Id = {Id}, Username = {Username}, Permissions = {Permissions}, IsAdministrator = {IsAdministrator}, PersonId = {PersonId}, LoginId = {LoginId}, ");
        builder.Append(CultureInfo.InvariantCulture, $"LoginProfileHash = {(LoginProfileHash is null ? "not set" : "set")}, LoginProfileTokenIssuedOn = {LoginProfileTokenIssuedOn}, SystemEntityType = {SystemEntityType}");
        return true;
    }
}
