using Desic.Domain.Iso3166Countries;
using System.Globalization;
using System.Text.Json;

namespace Desic.Infrastructure.Data.Iso3166Countries;

// reads the embedded files of Unicode CLDR: codeMappings.json has the codes, and territories.json the English names
internal static class Iso3166CountriesReader
{
    private const int FirstPrivateIsoId = 900; // 900 to 999 are for private use, e.g. Kosovo (983) and the European Union (967) in CLDR

    internal static IEnumerable<Iso3166Country> Read()
    {
        using var codes = Parse("codeMappings.json");
        using var territories = Parse("territories.json");
        var names = territories.RootElement.GetProperty("main").GetProperty("en").GetProperty("localeDisplayNames").GetProperty("territories");
        foreach (var item in codes.RootElement.GetProperty("supplemental").GetProperty("codeMappings").EnumerateObject())
        {
            // former countries have no name; some have the same number as the country that replaced them, e.g. BU (Burma) and MM (Myanmar)
            if (item.Name.Length != Iso3166Country.LengthAlpha2 || !names.TryGetProperty(item.Name, out var name)) continue;
            if (!item.Value.TryGetProperty("_numeric", out var numeric)) continue; // e.g. AC (Ascension Island), which isn't a country in ISO 3166-1
            var isoId = int.Parse(numeric.GetString()!, CultureInfo.InvariantCulture);
            if (isoId >= FirstPrivateIsoId) continue;
            yield return new Iso3166Country
            {
                IsoId = isoId,
                Alpha2 = item.Name.ToLowerInvariant(), // the filter of the countries relies on lowercase codes
                Alpha3 = item.Value.GetProperty("_alpha3").GetString()!.ToLowerInvariant(),
                Name = name.GetString()!.Replace('\u2019', '\''), // the curly apostrophe of "Côte d’Ivoire" isn't on a keyboard, so searching for it would find nothing
            };
        }
    }

    private static JsonDocument Parse(string fileName)
    {
        var resourceName = $"{typeof(Iso3166CountriesReader).Namespace}.{fileName}";
        using var stream = typeof(IAssemblyReference).Assembly.GetManifestResourceStream(resourceName) ?? throw new InvalidOperationException($"Resource {resourceName} was not found");
        return JsonDocument.Parse(stream);
    }
}
