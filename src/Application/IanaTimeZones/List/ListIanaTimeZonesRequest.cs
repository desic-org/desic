using Desic.Application.Common;
using Desic.Application.Common.Models;
using DispatchR.Abstractions.Send;

namespace Desic.Application.IanaTimeZones.List;

// always ordered by name, and without filters, until something needs them
public sealed record ListIanaTimeZonesRequest : IRequest<ListIanaTimeZonesRequest, Task<Result<ListIanaTimeZonesResult>>>
{
    public Pagination Pagination { get; init; } = new();
}
