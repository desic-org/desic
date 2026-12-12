using Desic.Domain.Common.Entities;
using Desic.Domain.Common.Interfaces;
using Desic.Domain.EntityTypes;

namespace Desic.Domain.Users;

public class User : SoftDeletableEntity, IStaticEntityType, IReadOnlyNameable, IReadOnlyUser, IVersioned
{
    public static SystemEntityType ClassEntityType => SystemEntityTypes.User;
    public override SystemEntityType SystemEntityType => ClassEntityType;

    public bool IsActive
    {
        get => _isActive ?? true;
        set => _isActive = value;
    }
    private bool? _isActive;
    public required string Username { get; set; }
    public required Guid PersonId { get; set; }
    public Guid Version { get; set; }

    string IReadOnlyNameable.Name => Username;

    public const int MaxLengthUsername = 100;
    public const int MinLengthUsername = 5;
    // alphanumeric characters, hyphens '-', periods '.', and underscores '_'; no consecutive special characters, nor at start/end
    // the separator in the group must not be optional, since the many ways to match the same text would make invalid usernames extremely slow to reject
    // "$" alone would allow a newline at the end; "\z" would not, but is not supported by JavaScript (the pattern is included in the OpenAPI document)
    public const string RegexUsername = @"^[a-zA-Z0-9]+([._-][a-zA-Z0-9]+)*$(?!\n)";
}