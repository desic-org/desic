using Desic.Application.Common.Extensions;
using Desic.Application.Common.Interfaces;
using Desic.Domain.People;
using Desic.Domain.Users;

namespace Desic.Application.Users;

public static class QueryableExtensions
{
    public static IQueryable<User> ApplyFilter(this IQueryable<User> source, UsersFilter filter)
    {
        var result = source.ApplyCommonFilters(filter);
        if (filter.IsActive != null) result = result.Where(x => x.IsActive == filter.IsActive);
        if (filter.Username != null) result = result.Where(x => x.Username == filter.Username);
        if (filter.UsernameContains != null) result = result.WhereContains(filter.UsernameContains, x => x.Username);
        return result;
    }

    // many users have the same IsActive value (and some possibly the same CreatedOn); the database can return those in a different order for each query,
    // so without the id at the end users could be repeated or missing when going through the pages (EF Core leaves it out if the id is already used)
    public static IOrderedQueryable<User> OrderBy(this IQueryable<User> source, IOrderingMethod<UsersOrderingProperty> orderingMethod)
        => new UsersOrderer().ApplyOrderingMethod(source, orderingMethod).ThenBy(x => x.Id);

    // also used in a query that ignores the soft delete filter: see WithDeleted before reading another table here
    public static IQueryable<UserView> SelectToView(this IQueryable<User> source, IQueryable<Person> people)
        => source.Select(x => new UserView(x) { IsActive = x.IsActive, Username = x.Username, PersonId = x.PersonId, DisplayName = people.Where(p => p.Id == x.PersonId).Select(p => p.DisplayName).FirstOrDefault() });
}
