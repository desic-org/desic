namespace Desic.Application.Common.Models;

/// <summary>Who did it: a user, or a part of the system, such as a process.</summary>
public class RequiredBy
{
    public Guid Id { get; set; }
    /// <summary>The name at that moment, e.g. the username of a user, which can be another one now.</summary>
    public string? Name { get; set; }
    public RequiredByType Type { get; set; } = new();
}
