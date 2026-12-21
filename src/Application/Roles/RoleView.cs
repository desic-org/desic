using Desic.Application.Common.Models;
using Desic.Domain.Roles;

namespace Desic.Application.Roles;

public class RoleView : SoftDeletableModel
{
    public RoleView() : base() { }
    public RoleView(Role entity) : base(entity) { }
    public required string Name { get; set; }
}
