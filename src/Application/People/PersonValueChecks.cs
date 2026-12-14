using Desic.Application.CldrLocales;
using Desic.Application.Common.Interfaces;
using Desic.Domain.People;
using FluentValidation.Results;
using Microsoft.EntityFrameworkCore;

namespace Desic.Application.People;

// a new locale or time zone has to be in the list that the user chooses from; a saved one that isn't (e.g. from a token) can stay
internal static class PersonValueChecks
{
    internal static void CheckLocale(this List<ValidationFailure> failures, ICldrLocales locales, string? current, string? requested)
    {
        if (requested == null || requested == current || locales.Contains(requested)) return;
        failures.Add(new ValidationFailure(nameof(Person.Locale), $"'{requested}' is not a known locale"));
    }

    internal static async Task CheckTimeZoneAsync(this List<ValidationFailure> failures, IApplicationDbContext dbContext, string? current, string? requested, CancellationToken cancellationToken)
    {
        if (requested == null || requested == current) return;
        var names = await dbContext.IanaTimeZones.Where(x => x.Name == requested).Select(x => x.Name).ToListAsync(cancellationToken);
        if (names.Contains(requested, StringComparer.Ordinal)) return; // compared again, because SQL Server ignores case
        failures.Add(new ValidationFailure(nameof(Person.TimeZone), $"'{requested}' is not a known time zone"));
    }
}
