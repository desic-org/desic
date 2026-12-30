using Desic.Application.Common;
using DispatchR.Abstractions.Send;

namespace Desic.Application.Users.SuggestUsername;

// deliberately doesn't check whether the username is taken: anyone with a login could then find out which usernames exist, without registering
public sealed class SuggestUsernameRequestHandler : IRequestHandler<SuggestUsernameRequest, Task<Result<SuggestUsernameResult>>>
{
    public Task<Result<SuggestUsernameResult>> Handle(SuggestUsernameRequest request, CancellationToken cancellationToken)
    {
        var profile = request.Profile;
        var username = UsernameSuggestion.Create(request.PreferredUsername)
            ?? UsernameSuggestion.Create(profile.EmailAddress)
            ?? UsernameSuggestion.Create(string.Join('.', new[] { profile.GivenName, profile.FamilyName }.Where(x => x is not null)));
        return Task.FromResult(new Result<SuggestUsernameResult>(new SuggestUsernameResult { Username = username }));
    }
}
