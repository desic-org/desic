namespace Desic.Application.Users.Create;

public sealed record CreateUser
{
    /// <summary>Letters (<c>a</c> to <c>z</c>) and digits, with a single <c>.</c>, <c>_</c> or <c>-</c> between them. No two users can have the same username, and capitals don't make a difference: <c>Jane.Doe</c> and <c>jane.doe</c> are the same.</summary>
    /// <example>jane.doe</example>
    // validated by CreateUserValidator (FluentValidation); "required" also makes the property mandatory in the request body json
    public required string Username { get; init; }
}
