using Desic.Application.Common.Infrastructure;
using Desic.Application.Common.Models;
using Desic.Domain.Authorization;
using System.ComponentModel;
using System.Globalization;
using System.Text;

namespace Desic.Application.Users;

public sealed record UsersFilter : SoftDeletableFilter
{
    [Description("`true`: only users who are active. `false`: only users who are disabled.")]
    public bool? IsActive { get; init; }

    [Description($"Only users who have the role with this name. Capitals don't make a difference. A role that doesn't exist is not an error. This filter also needs the permission `{Permissions.Users.ReadAccess}`.")]
    public string? Role { get; init; } // the name of a role that the users have; applied by ListUsersRequestHandler, because it needs a query of its own

    [Description($"Only users who have the role with this id. {Filters.SeveralValues} A role that doesn't exist is not an error. This filter also needs the permission `{Permissions.Users.ReadAccess}`.")]
    public IReadOnlyList<Guid>? RoleId { get; init; } // applied by ListUsersRequestHandler, like Role

    [Description("Only the user with exactly this username. Capitals don't make a difference.")]
    public string? Username { get; init; }

    [Description("Only users with this text in their username, at most 100 characters. Capitals don't make a difference.")]
    public string? UsernameContains { get; init; }

    protected override bool PrintMembers(StringBuilder builder)
    {
        base.PrintMembers(builder);
        builder.Append(CultureInfo.InvariantCulture, $", IsActive = {IsActive}, Role = {Role}, RoleId = {Print(RoleId)}, Username = {Username}, UsernameContains = {UsernameContains}");
        return true;
    }
}
