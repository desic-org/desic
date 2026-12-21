using Desic.Application.Common.Infrastructure;
using Desic.Application.Common.Models;
using System.ComponentModel;

namespace Desic.Application.Users;

public sealed record UsersFilter : SoftDeletableFilter
{
    [Description(Filters.DescriptionNonNullExact)]
    public bool? IsActive { get; init; }

    [Description(Filters.DescriptionNonNullExactIgnoreCase)]
    public string? Username { get; init; }

    [Description(Filters.DescriptionNonNullStringContains)]
    public string? UsernameContains { get; init; }
}
