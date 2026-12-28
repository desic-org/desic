using Desic.Application.Common.Infrastructure;
using Desic.Application.Common.Models;
using Desic.Domain.Processes;
using System.ComponentModel;

namespace Desic.Application.Processes;

public sealed record ProcessesFilter : ModifiableFilter
{
    [Description("Only processes with exactly this name. Capitals make a difference.")]
    public string? Name { get; init; }

    [Description("Only processes with this text in their name, at most 250 characters. Capitals don't make a difference.")]
    public string? NameContains { get; init; }

    [Description($"Only processes that started at this moment or earlier. {Filters.DateFormat}")]
    public DateTime? StartedOnMax { get; init; }

    [Description($"Only processes that started at this moment or later. {Filters.DateFormat}")]
    public DateTime? StartedOnMin { get; init; }

    [Description("Only processes with this status. You can only give one.")]
    public ProcessStatus? Status { get; init; }
}
