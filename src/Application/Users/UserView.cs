using Desic.Application.Common.Models;
using Desic.Domain.Users;

namespace Desic.Application.Users;

/// <summary>A user in a list.</summary>
public class UserView : SoftDeletableModel
{
    public UserView() : base() { }
    public UserView(User entity) : base(entity) { }
    /// <summary><c>false</c> means that the user is disabled, and can't use the api until someone enables them.</summary>
    public required bool IsActive { get; set; }
    /// <summary>The id of the person with the names and contact details of this user, see People.</summary>
    public required Guid PersonId { get; set; }
    /// <summary>The display name of the person of this user. Only there if the person has one.</summary>
    public string? DisplayName { get; set; }
    /// <summary>No two users have the same username. It can change, so use <c>id</c> to remember a user.</summary>
    public required string Username { get; set; }
}
