using Desic.Application.Authorization;
using FluentValidation;

namespace Desic.Application.Roles.ChangePermissions;

public class ChangeRolePermissionsValidator : AbstractValidator<ChangeRolePermissions>
{
    public ChangeRolePermissionsValidator()
    {
        RuleFor(x => x.AddPermissions).ValidList();
        RuleForEach(x => x.AddPermissions).ExistingPermission().When(x => x.AddPermissions.ItemsAreChecked());
        RuleFor(x => x.RemovePermissions).ValidList().NotAdded(x => x.AddPermissions);
        RuleForEach(x => x.RemovePermissions).PermissionToRemove().When(x => x.RemovePermissions.ItemsAreChecked());
    }
}
