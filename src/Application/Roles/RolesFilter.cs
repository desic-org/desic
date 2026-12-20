using Desic.Application.Common.Infrastructure;
using Desic.Application.Common.Models;
using System.ComponentModel;

namespace Desic.Application.Roles;

public sealed record RolesFilter : BaseFilter
{
    [Description(Filters.DescriptionNonNullExactIgnoreCase)]
    public string? Name { get; init; }

    [Description(Filters.DescriptionNonNullStringContains)]
    public string? NameContains { get; init; }
}
