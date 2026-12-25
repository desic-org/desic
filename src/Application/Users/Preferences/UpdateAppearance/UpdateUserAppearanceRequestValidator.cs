using FluentValidation;

namespace Desic.Application.Users.Preferences.UpdateAppearance;

public class UpdateUserAppearanceRequestValidator : AbstractValidator<UpdateUserAppearanceRequest>
{
    public UpdateUserAppearanceRequestValidator()
    {
        // the api also accepts the number of a value, which can be one that doesn't exist
        RuleFor(x => x.Model.MainColor).IsInEnum().OverridePropertyName(nameof(UpdateUserAppearance.MainColor));
        RuleFor(x => x.Model.Theme).IsInEnum().OverridePropertyName(nameof(UpdateUserAppearance.Theme));
    }
}
