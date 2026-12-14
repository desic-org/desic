using FluentValidation;

namespace Desic.Application.Users.Register;

public class RegisterUserValidator : AbstractValidator<RegisterUser>
{
    public RegisterUserValidator()
    {
        RuleFor(u => u.Username).ValidUsername();
        // no rules for the locale and time zone: an invalid one is ignored (see RegisterUser)
    }
}
