using Desic.Application.Common.Models;
using System.ComponentModel;

namespace Desic.Application.Roles;

public sealed record RolesFilter : SoftDeletableFilter
{
    [Description("Only roles with exactly this name. Capitals don't make a difference. With deleted roles there can be more than one.")]
    public string? Name { get; init; }

    [Description("Only roles with this text in their name, at most 100 characters. Capitals don't make a difference.")]
    public string? NameContains { get; init; }
}
