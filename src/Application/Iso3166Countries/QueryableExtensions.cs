using Desic.Application.Common.Extensions;
using Desic.Application.Common.Interfaces;

namespace Desic.Application.Iso3166Countries;

public static class QueryableExtensions
{
    public static IQueryable<T> ApplyFilter<T>(this IQueryable<T> source, Iso3166CountriesFilter filter) where T : Domain.Iso3166Countries.IReadOnlyIso3166Country, Domain.Common.Interfaces.IReadOnlyGuidId
    {
        // both codes are stored in lowercase, and not every database ignores case when comparing
        var alpha2 = filter.Alpha2?.ToLowerInvariant();
        var alpha3 = filter.Alpha3?.ToLowerInvariant();

        var result = source;
        if (alpha2 != null) result = result.Where(x => x.Alpha2 == alpha2);
        if (alpha3 != null) result = result.Where(x => x.Alpha3 == alpha3);
        if (filter.Id != null) result = result.Where(x => x.Id == filter.Id);
        if (filter.IsoId != null) result = result.Where(x => x.IsoId == filter.IsoId);
        if (filter.Name != null) result = result.Where(x => x.Name == filter.Name);
        if (filter.NameContains != null) result = result.WhereContains(filter.NameContains, x => x.Name);
        return result;
    }

    public static IOrderedQueryable<T> OrderBy<T>(this IQueryable<T> source, IOrderingMethod<Iso3166CountriesOrderingProperty> orderingMethod) where T : Domain.Iso3166Countries.IReadOnlyIso3166Country, Domain.Common.Interfaces.IReadOnlyGuidId
    {
        return new Iso3166CountriesOrderer<T>().ApplyOrderingMethod(source, orderingMethod);
    }

    public static IQueryable<Iso3166CountryModel> SelectToModel<T>(this IQueryable<T> source) where T : Domain.Iso3166Countries.IReadOnlyIso3166CountryEntity
        => source.Select(x => new Iso3166CountryModel(x));

    public static IQueryable<Iso3166CountryView> SelectToView<T>(this IQueryable<T> source) where T : Domain.Iso3166Countries.IReadOnlyGuidIdIso3166Country
        => source.Select(x => new Iso3166CountryView(x));
}
