using Desic.Application.Common.Models;
using System.ComponentModel;

namespace Desic.Application.Iso3166Countries;

public sealed record Iso3166CountriesFilter : ModifiableFilter
{
    [Description("Only the country with this code of two letters (ISO 3166-1 alpha-2), e.g. `nl`. Capitals don't make a difference.")]
    public string? Alpha2 { get; init; }

    [Description("Only the country with this code of three letters (ISO 3166-1 alpha-3), e.g. `nld`. Capitals don't make a difference.")]
    public string? Alpha3 { get; init; }

    [Description("Only the country with this numeric code (ISO 3166-1 numeric), e.g. `528`.")]
    public int? IsoId { get; init; }

    [Description("Only the country with exactly this name. Capitals make a difference: `albania` doesn't find Albania.")]
    public string? Name { get; init; }

    [Description("Only countries with this text in their name, at most 100 characters. Capitals don't make a difference.")]
    public string? NameContains { get; init; }
}
