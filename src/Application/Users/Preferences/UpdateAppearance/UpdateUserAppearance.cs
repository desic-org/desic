using Desic.Domain.UserAppearances;

namespace Desic.Application.Users.Preferences.UpdateAppearance;

public sealed record UpdateUserAppearance
{
    public required MainColor MainColor { get; init; }
    public required Theme Theme { get; init; }
}
