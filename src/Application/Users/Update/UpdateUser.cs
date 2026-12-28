namespace Desic.Application.Users.Update;

// replaces all of these values; being disabled or deleted is deliberately not one of them, since that has its own rules
public sealed record UpdateUser
{
    /// <summary>Letters (<c>a</c> to <c>z</c>) and digits, with a single <c>.</c>, <c>_</c> or <c>-</c> between them. No two users can have the same username, and capitals don't make a difference: <c>Jane.Doe</c> and <c>jane.doe</c> are the same.</summary>
    /// <example>jane.doe</example>
    public required string Username { get; init; }
}
