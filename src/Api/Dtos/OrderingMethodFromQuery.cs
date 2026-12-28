using System.ComponentModel;

namespace Desic.Api.Dtos;

// open api does not currently support custom object array/list types as query parameters
// so this class is designed to use primitive array types which is supported, e.g. ?orderBy=Name&asc=true&orderBy=Id&asc=false
public sealed record OrderingMethodFromQuery<T> where T : struct, Enum
{
    [Description("What to order the list by. Repeat the parameter for more than one value, at most 3. Each value can be used only once.")]
    public List<T> OrderBy { get; init; } = [];
    [Description("The direction of each `OrderBy` value, in the same order: `true` is ascending (the default), `false` is descending. There can't be more `Asc` values than `OrderBy` values.")]
    public List<bool> Asc { get; init; } = [];
}
