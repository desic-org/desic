namespace Desic.Application.Roles.Update;

public sealed record UpdateRole
{
    /// <summary>The name can't start or end with a space, and can't contain line breaks and most invisible characters.</summary>
    /// <example>Support</example>
    public required string Name { get; init; }
}
