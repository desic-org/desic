namespace Desic.Application.CldrLocales;

// the locales that a person can choose: the ones of CLDR that have a region, e.g. nl-NL
public interface ICldrLocales
{
    IReadOnlyList<string> Tags { get; } // ordered, each once
    bool Contains(string tag); // exact, including capitals
}
