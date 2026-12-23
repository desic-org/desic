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

    public static IOrderedQueryable<User> OrderBy(this IQueryable<User> source, IOrderingMethod<UsersOrderingProperty> orderingMethod)
        => new UsersOrderer().ApplyOrderingMethod(source, orderingMethod);

    public static IQueryable<UserView> SelectToView(this IQueryable<User> source, IQueryable<Person> people)
        => source.Select(x => new UserView(x) { IsActive = x.IsActive, Username = x.Username, PersonId = x.PersonId, DisplayName = people.Where(p => p.Id == x.PersonId).Select(p => p.DisplayName).FirstOrDefault() });
}
