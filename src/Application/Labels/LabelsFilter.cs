using Desic.Application.Common.Models;
using System.ComponentModel;

namespace Desic.Application.Labels;

public sealed record LabelsFilter : ModifiableFilter
{
    [Description("Only labels with exactly this name, e.g. `System`. Capitals make a difference.")]
    public string? Name { get; init; }

    [Description("Only labels with this text in their name, at most 250 characters. Capitals don't make a difference.")]
    public string? NameContains { get; init; }
}
