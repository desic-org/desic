using Desic.Application.Common.Models;
using Desic.Domain.Common.Interfaces;

namespace Desic.Application.Common.Extensions;

// applies the filters that lists share
internal static class CommonFilterExtensions
{
    public static IQueryable<T> ApplyCommonFilters<T>(this IQueryable<T> source, BaseFilter filter) where T : IReadOnlyGuidId
        => filter.Id == null ? source : source.Where(x => filter.Id.Contains(x.Id));
}
