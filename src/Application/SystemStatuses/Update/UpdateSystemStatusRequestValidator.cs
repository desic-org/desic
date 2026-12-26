using FluentValidation;

namespace Desic.Application.SystemStatuses.Update;

public class UpdateSystemStatusRequestValidator : AbstractValidator<UpdateSystemStatusRequest>
{
    public UpdateSystemStatusRequestValidator()
    {
        // the property name is cleared so failures are keyed as in the request body (e.g. "Message", not "Model.Message")
        RuleFor(x => x.Model).SetValidator(new UpdateSystemStatusValidator()).OverridePropertyName(string.Empty);
    }
}
