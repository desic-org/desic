using Desic.Application.Common;
using Desic.Application.Common.Models;
using DispatchR.Abstractions.Send;

namespace Desic.Application.CldrLocales.List;

// always ordered by tag, and without filters, until something needs them
public sealed record ListCldrLocalesRequest : IRequest<ListCldrLocalesRequest, Task<Result<ListCldrLocalesResult>>>
{
    public Pagination Pagination { get; init; } = new();
}
