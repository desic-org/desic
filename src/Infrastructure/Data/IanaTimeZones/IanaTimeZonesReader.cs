namespace Desic.Infrastructure.Data.IanaTimeZones;

internal sealed record IanaTimeZoneRecord(string Name, string? CountryAlpha2, string? Comments);

// reads the embedded zone.tab; CsvResourceReader can't, because the file has no header row and one of its comments has a quotation mark
internal static class IanaTimeZonesReader
{
    internal static readonly string ResourceName = $"{typeof(IanaTimeZonesReader).Namespace}.zone.tab";

    internal static IEnumerable<IanaTimeZoneRecord> Read()
    {
        using var stream = typeof(IAssemblyReference).Assembly.GetManifestResourceStream(ResourceName) ?? throw new InvalidOperationException($"Resource {ResourceName} was not found");
        using var reader = new StreamReader(stream);
        while (reader.ReadLine() is { } line)
        {
            if (line.Length == 0 || line.StartsWith('#')) continue;
            var columns = line.Split('\t'); // country code, coordinates, name and optional comments
            yield return new IanaTimeZoneRecord(Name: columns[2], CountryAlpha2: columns[0].ToLowerInvariant(), Comments: columns.ElementAtOrDefault(3)); // the codes of the countries are stored in lowercase
        }
        yield return new IanaTimeZoneRecord(Name: "UTC", CountryAlpha2: null, Comments: null); // belongs to no country, so it isn't in the file
    }
}
