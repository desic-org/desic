using Desic.Application.CldrLocales;
using System.Text.Json;

namespace Desic.Infrastructure.Data.CldrLocales;

// reads the embedded files once, when it is created (a singleton)
internal sealed class CldrLocalesReader : ICldrLocales
{
    private readonly HashSet<string> _tags;

    public CldrLocalesReader()
    {
        // a locale that is the default for its language, e.g. de-DE for "de", is only in the second file
        using var available = Parse("availableLocales.json");
        using var defaultContent = Parse("defaultContent.json");
        _tags = available.RootElement.GetProperty("availableLocales").GetProperty("full").EnumerateArray()
            .Concat(defaultContent.RootElement.GetProperty("defaultContent").EnumerateArray())
            .Select(x => x.GetString()!)
            .Where(HasRegion)
            .ToHashSet(StringComparer.Ordinal);
        Tags = [.. _tags.Order(StringComparer.Ordinal)];
    }

    public IReadOnlyList<string> Tags { get; }

    public bool Contains(string tag) => _tags.Contains(tag);

    private static JsonDocument Parse(string fileName)
    {
        var resourceName = $"{typeof(CldrLocalesReader).Namespace}.{fileName}";
        using var stream = typeof(IAssemblyReference).Assembly.GetManifestResourceStream(resourceName) ?? throw new InvalidOperationException($"Resource {resourceName} was not found");
        return JsonDocument.Parse(stream);
    }

    // a part of two capitals (NL) or three digits (419, Latin America) after the language; a script (Hant) and a variant (valencia) are longer
    private static bool HasRegion(string tag) => tag.Split('-').Skip(1).Any(x => (x.Length == 2 && x.All(char.IsAsciiLetterUpper)) || (x.Length == 3 && x.All(char.IsAsciiDigit)));
}
