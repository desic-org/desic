using Desic.Application.Common.Models;
using FluentValidation;

namespace Desic.Application.Common.Validators;

public class SoftDeletableFilterValidator : AbstractValidator<SoftDeletableFilter>
{
    public SoftDeletableFilterValidator()
    {
        Include(new ModifiableFilterValidator());
        RuleFor(x => x.DeletedById).ValidValueCount().OnlyWithDeleted();
        RuleFor(x => x.DeletedByTypeKey).ValidEntityTypeKeys().OnlyWithDeleted();
        RuleFor(x => x.DeletedOnMax).OnlyWithDeleted();
        RuleFor(x => x.DeletedOnMin).OnlyWithDeleted();
    }
}
