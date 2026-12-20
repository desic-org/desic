using Desic.Application.Common.Infrastructure;
using Desic.Application.Common.Models;
using System.ComponentModel;

namespace Desic.Application.Roles;

public sealed record RolesFilter : Filter
{
    [Description(Filters.DescriptionNonNullExact)]
    public Guid? Id { get; init; }

    [Description(Filters.DescriptionNonNullExactIgnoreCase)]
    public string? Name { get; init; }

    [Description(Filters.DescriptionNonNullStringContains)]
    public string? NameContains { get; init; }
}
