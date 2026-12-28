using Desic.Application.Common.Models;
using Desic.Domain.Roles;

namespace Desic.Application.Roles;

/// <summary>A role in a list, without its permissions.</summary>
public class RoleView : SoftDeletableModel
{
    public RoleView() : base() { }
    public RoleView(Role entity) : base(entity) { }
    public required string Name { get; set; }
}
