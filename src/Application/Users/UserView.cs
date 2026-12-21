using Desic.Application.Common.Models;
using Desic.Domain.Users;

namespace Desic.Application.Users;

public class UserView : SoftDeletableModel
{
    public UserView() : base() { }
    public UserView(User entity) : base(entity) { }
    public required bool IsActive { get; set; }
    public required Guid PersonId { get; set; }
    public string? DisplayName { get; set; }
    public required string Username { get; set; }
}
