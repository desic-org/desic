using Desic.Application.Common.Validators;
using FluentValidation;

namespace Desic.Application.Users.List;

// runs in the mediator pipeline (ValidationBehavior) before the handler
public class ListUsersRequestValidator : AbstractValidator<ListUsersRequest>
{
    public ListUsersRequestValidator()
    {
        // the property names are cleared so failures are keyed by the query parameter ("OrderBy", not "OrderingMethod.OrderBy")
        RuleFor(x => x.Filter).SetValidator(new SoftDeletableFilterValidator()).OverridePropertyName(string.Empty);
        RuleFor(x => x.OrderingMethod).SetValidator(new OrderingMethodValidator()).OverridePropertyName(string.Empty);
    }
}
