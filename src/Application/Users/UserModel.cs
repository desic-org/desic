using Desic.Application.Common.Models;
using Desic.Domain.Common.Entities;
using System.Text.Json.Serialization;

namespace Desic.Application.Users;

public class UserModel : SoftDeletableModel
{
    public UserModel() : base() { }
    public UserModel(SoftDeletableEntity entity) : base(entity) { }
    /// <summary><c>false</c> means that the user is disabled, and can't use the api until someone enables them.</summary>
    public required bool IsActive { get; set; }
    /// <summary>The id of the person with the names and contact details of this user, see People.</summary>
    public required Guid PersonId { get; set; }
    /// <summary>The display name of the person of this user. Only there if the person has one.</summary>
    public string? DisplayName { get; set; }
    /// <summary>No two users have the same username. It can change, so use <c>id</c> to remember a user.</summary>
    public required string Username { get; set; }
    [JsonIgnore] // returned by the Api in the ETag header instead
    public Guid Version { get; set; }
}
