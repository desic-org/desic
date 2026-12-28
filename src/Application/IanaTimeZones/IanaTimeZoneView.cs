namespace Desic.Application.IanaTimeZones;

public class IanaTimeZoneView
{
    /// <summary>Identifies the time zone, e.g. <c>Europe/Amsterdam</c>. Use exactly this value for the <c>timeZone</c> of a person.</summary>
    public required string Name { get; set; }
    /// <summary>The code of two letters of its country, in lowercase. Only there if the time zone has a country, e.g. not for <c>UTC</c>.</summary>
    public string? CountryAlpha2 { get; set; }
    /// <summary>The name of its country, in English. Only there if the time zone has a country.</summary>
    public string? CountryName { get; set; }
    /// <summary>Which part of the country it is for, in English. Usually only there if the country has more than one time zone.</summary>
    public string? Comments { get; set; }
}
