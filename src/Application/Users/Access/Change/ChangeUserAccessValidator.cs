using Desic.Application.Authorization;
using FluentValidation;

namespace Desic.Application.Users.Access.Change;

// whether the roles to add exist is up to the handler
public class ChangeUserAccessValidator : AbstractValidator<ChangeUserAccess>
{
    public ChangeUserAccessValidator()
    {
        RuleFor(x => x.AddRoleIds).ValidList();
        RuleForEach(x => x.AddRoleIds).NotEmpty().When(x => x.AddRoleIds.ItemsAreChecked());
        RuleFor(x => x.RemoveRoleIds).ValidList().NotAdded(x => x.AddRoleIds);
        RuleForEach(x => x.RemoveRoleIds).NotEmpty().When(x => x.RemoveRoleIds.ItemsAreChecked());

        RuleFor(x => x.AddPermissions).ValidList();
        RuleForEach(x => x.AddPermissions).ExistingPermission().When(x => x.AddPermissions.ItemsAreChecked());
        RuleFor(x => x.RemovePermissions).ValidList().NotAdded(x => x.AddPermissions);
        RuleForEach(x => x.RemovePermissions).PermissionToRemove().When(x => x.RemovePermissions.ItemsAreChecked());
    }
}
