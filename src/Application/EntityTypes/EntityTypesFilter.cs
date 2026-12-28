using Desic.Application.Common.Models;
using System.ComponentModel;

namespace Desic.Application.EntityTypes;

public sealed record EntityTypesFilter : BaseFilter
{
    [Description("Only the entity type with exactly this key, e.g. `user`. Capitals make a difference.")]
    public string? Key { get; init; }

    [Description("Only the entity type with exactly this name, e.g. `User`. Capitals make a difference.")]
    public string? Name { get; init; }

    [Description("Only entity types with this text in their name, at most 50 characters. Capitals don't make a difference.")]
    public string? NameContains { get; init; }
}
