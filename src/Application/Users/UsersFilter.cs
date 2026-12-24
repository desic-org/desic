using Desic.Application.Common.Infrastructure;
using Desic.Application.Common.Models;
using Desic.Domain.Authorization;
using System.ComponentModel;

namespace Desic.Application.Users;

public sealed record UsersFilter : SoftDeletableFilter
{
    [Description(Filters.DescriptionNonNullExact)]
    public bool? IsActive { get; init; }

    [Description("If non-null only the users who have the role with this name, ignoring case. Needs the permission " + Permissions.Users.ManageAccess)]
    public string? Role { get; init; } // the name of a role that the users have; applied by ListUsersRequestHandler, because it needs a query of its own

    [Description(Filters.DescriptionNonNullExactIgnoreCase)]
    public string? Username { get; init; }

    [Description(Filters.DescriptionNonNullStringContains)]
    public string? UsernameContains { get; init; }
}
