using Desic.Domain.SystemStatuses;
using FluentValidation;

namespace Desic.Application.SystemStatuses.Update;

public class UpdateSystemStatusValidator : AbstractValidator<UpdateSystemStatus>
{
    public UpdateSystemStatusValidator()
    {
        RuleFor(x => x.Mode).IsInEnum(); // the api also accepts the number of a value, which can be one that doesn't exist
        RuleFor(x => x.Message).MaximumLength(SystemStatus.MaxLengthMessage).Matches(SystemStatus.RegexMessage);
    }
}
