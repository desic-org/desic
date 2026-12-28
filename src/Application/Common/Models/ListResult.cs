using Desic.Application.Common.Interfaces;

namespace Desic.Application.Common.Models;

public class ListResult<T> : IListResult<T>
{
    /// <summary>How many items were skipped, as in the request.</summary>
    public int StartIndex { get; init; }
    /// <summary>How many items match the filters, on all pages together. Only there if you asked for it with <c>IncludeTotalCount=true</c>.</summary>
    public int? TotalCount { get; init; }
    /// <summary>The items of this page.</summary>
    public IReadOnlyCollection<T> Items { get; init; } = [];
}
