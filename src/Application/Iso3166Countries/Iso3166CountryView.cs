using Desic.Application.Common.Models;
using Desic.Domain.Iso3166Countries;
using System.Diagnostics.CodeAnalysis;

namespace Desic.Application.Iso3166Countries;

public class Iso3166CountryView : ModifiableModel, IIso3166Country
{
    public Iso3166CountryView() : base() { }

    [SetsRequiredMembers]
    public Iso3166CountryView(IReadOnlyIso3166CountryEntity source) : base(source)
    {
        this.UpdateFrom(source);
    }

    /// <summary>The numeric code (ISO 3166-1 numeric). This is a number, so <c>4</c> and not <c>004</c>.</summary>
    public required int IsoId { get; set; }
    /// <summary>The code of two letters (ISO 3166-1 alpha-2) in lowercase, e.g. <c>nl</c>.</summary>
    public required string Alpha2 { get; set; } = null!;
    /// <summary>The code of three letters (ISO 3166-1 alpha-3) in lowercase, e.g. <c>nld</c>.</summary>
    public required string Alpha3 { get; set; } = null!;
    /// <summary>The name in English.</summary>
    public required string Name { get; set; } = null!;
}
