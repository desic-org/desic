using Desic.Domain.Users;

namespace Desic.Application.Users;

public static class UserExtensions
{
    public static UserModel ToModel(this User source, string? displayName)
    {
        return new UserModel(source)
        {
            IsActive = source.IsActive,
            PersonId = source.PersonId,
            DisplayName = displayName,
            Username = source.Username,
            Version = source.Version,
        };
    }
}
