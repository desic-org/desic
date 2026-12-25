using Desic.Application.Common.Validators;
using Desic.Domain.Users;
using FluentValidation;

namespace Desic.Application.Users.List;

// runs in the mediator pipeline (ValidationBehavior) before the handler
public class ListUsersRequestValidator : AbstractValidator<ListUsersRequest>
{
    public ListUsersRequestValidator()
    {
        // the property names are cleared so failures are keyed by the query parameter ("OrderBy", not "OrderingMethod.OrderBy")
        RuleFor(x => x.Filter).SetValidator(new SoftDeletableFilterValidator()).OverridePropertyName(string.Empty);
        RuleFor(x => x.Filter.RoleId).ValidValueCount().OverridePropertyName(nameof(UsersFilter.RoleId));
        RuleFor(x => x.OrderingMethod).SetValidator(new OrderingMethodValidator()).OverridePropertyName(string.Empty);
        // no username is longer, so a longer search text can't match anything and only makes the database work harder
        RuleFor(x => x.Filter.UsernameContains).MaximumLength(User.MaxLengthUsername).OverridePropertyName(nameof(UsersFilter.UsernameContains));
    }
}
