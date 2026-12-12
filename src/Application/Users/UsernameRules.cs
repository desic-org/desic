using Desic.Domain.Users;
using FluentValidation;

namespace Desic.Application.Users;

internal static class UsernameRules
{
    internal static IRuleBuilderOptions<T, string> ValidUsername<T>(this IRuleBuilderInitial<T, string> ruleBuilder)
        => ruleBuilder
            .Cascade(CascadeMode.Stop) // a value that is too long is never matched
            .NotEmpty()
            .Length(User.MinLengthUsername, User.MaxLengthUsername)
            .Matches(User.RegexUsername);
}
