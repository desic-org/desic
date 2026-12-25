using Desic.Application.Common.Infrastructure;
using Desic.Application.Common.Models;
using Desic.Domain.Authorization;
using System.ComponentModel;
using System.Globalization;
using System.Text;

namespace Desic.Application.Users;

public sealed record UsersFilter : SoftDeletableFilter
{
    [Description(Filters.DescriptionNonNullExact)]
    public bool? IsActive { get; init; }

    [Description("If non-null only the users who have the role with this name, ignoring case. Needs the permission " + Permissions.Users.ReadAccess)]
    public string? Role { get; init; } // the name of a role that the users have; applied by ListUsersRequestHandler, because it needs a query of its own

    [Description($"Only users who have the role with this id. {Filters.SeveralValues} An id that isn't one of a role isn't an error. Needs the permission {Permissions.Users.ReadAccess}")]
    public IReadOnlyList<Guid>? RoleId { get; init; } // applied by ListUsersRequestHandler, like Role

    [Description(Filters.DescriptionNonNullExactIgnoreCase)]
    public string? Username { get; init; }

    [Description(Filters.DescriptionNonNullStringContains)]
    public string? UsernameContains { get; init; }

    protected override bool PrintMembers(StringBuilder builder)
    {
        base.PrintMembers(builder);
        builder.Append(CultureInfo.InvariantCulture, $", IsActive = {IsActive}, Role = {Role}, RoleId = {Print(RoleId)}, Username = {Username}, UsernameContains = {UsernameContains}");
        return true;
    }
}
