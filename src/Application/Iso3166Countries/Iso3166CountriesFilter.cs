using Desic.Application.Common.Infrastructure;
using Desic.Application.Common.Models;
using System.ComponentModel;

namespace Desic.Application.Iso3166Countries;

public sealed record Iso3166CountriesFilter : Filter
{
    [Description(Filters.DescriptionNonNullExactIgnoreCase)]
    public string? Alpha2 { get; init; }

    [Description(Filters.DescriptionNonNullExactIgnoreCase)]
    public string? Alpha3 { get; init; }

    [Description(Filters.DescriptionNonNullExact)]
    public Guid? Id { get; init; }

    [Description(Filters.DescriptionNonNullExact)]
    public int? IsoId { get; init; }

    [Description(Filters.DescriptionNonNullExact)]
    public string? Name { get; init; }

    [Description(Filters.DescriptionNonNullStringContains)]
    public string? NameContains { get; init; }
}
