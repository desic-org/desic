using Desic.Application.Common;
using Desic.Application.People.IdentityProvider;
using DispatchR.Abstractions.Send;
using System.Globalization;
using System.Text;

namespace Desic.Application.Users.SuggestUsername;

// makes a username from the values of the caller's access token, for someone who is going to register; it looks up nothing, so it can't tell anything about other users
public sealed record SuggestUsernameRequest : IRequest<SuggestUsernameRequest, Task<Result<SuggestUsernameResult>>>
{
    // the name of the login at the identity provider, as it is in the token: it can have any character and isn't unique
    public string? PreferredUsername { get; init; }
    // the values of the caller's access token (normalized)
    public IdentityProviderProfile Profile { get; init; } = IdentityProviderProfile.Empty;

    // the generated ToString with the preferred username reduced to set or not set: it is personal data and the request is logged
    private bool PrintMembers(StringBuilder builder)
    {
        builder.Append(CultureInfo.InvariantCulture, $"PreferredUsername = {(PreferredUsername is null ? "not set" : "set")}, Profile = {Profile}");
        return true;
    }
}
