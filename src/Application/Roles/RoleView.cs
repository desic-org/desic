using Desic.Application.Common.Models;
using Desic.Domain.Roles;

namespace Desic.Application.Roles;

public class RoleView : ModifiableModel
{
    public RoleView() : base() { }
    public RoleView(Role entity) : base(entity) { }
    public required string Name { get; set; }
}
