namespace Desic.Application.IanaTimeZones;

public class IanaTimeZoneView
{
    public required string Name { get; set; }
    public string? CountryAlpha2 { get; set; }
    public string? CountryName { get; set; }
    public string? Comments { get; set; }
}
