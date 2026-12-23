using Desic.Application.Common.Extensions;
using Desic.Application.Common.Interfaces;
using Desic.Domain.People;
using Desic.Domain.Users;

namespace Desic.Application.People;

public static class QueryableExtensions
{
    public static IQueryable<Person> ApplyFilter(this IQueryable<Person> source, PeopleFilter filter, IQueryable<User> users)
    {
        var result = source.ApplyCommonFilters(filter);
        if (filter.HasUser != null) result = filter.HasUser.Value ? result.Where(x => users.Any(u => u.PersonId == x.Id)) : result.Where(x => !users.Any(u => u.PersonId == x.Id));
        if (filter.NameContains != null) result = result.WhereContains(filter.NameContains, x => x.DisplayName, x => x.GivenName, x => x.FamilyName);
        return result;
    }

    public static IOrderedQueryable<Person> OrderBy(this IQueryable<Person> source, IOrderingMethod<PeopleOrderingProperty> orderingMethod)
        => new PeopleOrderer().ApplyOrderingMethod(source, orderingMethod);

    public static IQueryable<PersonView> SelectToView(this IQueryable<Person> source, IQueryable<User> users)
        => source.Select(x => new PersonView(x) { DisplayName = x.DisplayName, GivenName = x.GivenName, FamilyName = x.FamilyName, UserId = users.Where(u => u.PersonId == x.Id).Select(u => (Guid?)u.Id).FirstOrDefault() });
}
