using Desic.Application.Common.Infrastructure;
using Desic.Application.Common.Interfaces;
using System.ComponentModel;
using System.ComponentModel.DataAnnotations;

namespace Desic.Application.Common.Models;

public sealed record Pagination : IPagination
{
    [Description("How many items you want. Each list has its own maximum. If you ask for more, you get the maximum, without an error.")]
    [DefaultValue(ListRequests.DefaultCount)]
    [Range(minimum: 0, maximum: int.MaxValue)]
    public int Count { get; init; } = ListRequests.DefaultCount;

    [Description("Whether you also want `totalCount`: how many items match the filters, on all pages together.")]
    [DefaultValue(ListRequests.DefaultIncludeTotalCount)]
    public bool IncludeTotalCount { get; init; } = ListRequests.DefaultIncludeTotalCount;

    [Description("How many items to skip. For the next page, increase this by the number of items that you got.")]
    [DefaultValue(ListRequests.DefaultStartIndex)]
    [Range(minimum: 0, maximum: int.MaxValue)]
    public int StartIndex { get; init; } = ListRequests.DefaultStartIndex;
}
