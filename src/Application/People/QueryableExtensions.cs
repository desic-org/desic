using Desic.Application.Common.Extensions;
using Desic.Application.Common.Interfaces;
using Desic.Domain.People;
using Desic.Domain.Users;

namespace Desic.Application.People;

public static class QueryableExtensions
{
    // also used in a query that ignores the soft delete filter: see WithDeleted before reading another table here
    public static IQueryable<Person> ApplyFilter(this IQueryable<Person> source, PeopleFilter filter, IQueryable<User> users)
    {
        var result = source.ApplyCommonFilters(filter);
        if (filter.HasUser != null) result = filter.HasUser.Value ? result.Where(x => users.Any(u => u.PersonId == x.Id)) : result.Where(x => !users.Any(u => u.PersonId == x.Id));
        if (filter.NameContains != null) result = result.WhereContains(filter.NameContains, x => x.DisplayName, x => x.GivenName, x => x.FamilyName);
        return result;
    }

    // the names can be null or the same for many people (and some possibly have the same CreatedOn); the database can return those in a different order for each query,
    // so without the id at the end people could be repeated or missing when going through the pages (EF Core leaves it out if the id is already used)
    public static IOrderedQueryable<Person> OrderBy(this IQueryable<Person> source, IOrderingMethod<PeopleOrderingProperty> orderingMethod)
        => new PeopleOrderer().ApplyOrderingMethod(source, orderingMethod).ThenBy(x => x.Id);

    // also used in a query that ignores the soft delete filter: see WithDeleted before reading another table here
    public static IQueryable<PersonView> SelectToView(this IQueryable<Person> source, IQueryable<User> users)
        => source.Select(x => new PersonView(x) { DisplayName = x.DisplayName, GivenName = x.GivenName, FamilyName = x.FamilyName, UserId = users.Where(u => u.PersonId == x.Id).Select(u => (Guid?)u.Id).FirstOrDefault() });
}
