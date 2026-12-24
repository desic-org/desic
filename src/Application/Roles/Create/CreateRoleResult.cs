using Desic.Application.Common.Models;

namespace Desic.Application.Roles.Create;

public sealed class CreateRoleResult : CreateResult<RoleModel>
{
    public Guid Version { get; set; }
}
