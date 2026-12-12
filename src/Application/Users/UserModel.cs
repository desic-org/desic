using Desic.Application.Common.Models;
using Desic.Domain.Common.Entities;
using System.Text.Json.Serialization;

namespace Desic.Application.Users;

public class UserModel : SoftDeletableModel
{
    public UserModel() : base() { }
    public UserModel(SoftDeletableEntity entity) : base(entity) { }
    public required bool IsActive { get; set; }
    public required Guid PersonId { get; set; }
    public string? DisplayName { get; set; }
    public required string Username { get; set; }
    [JsonIgnore] // returned by the Api in the ETag header instead
    public Guid Version { get; set; }
}
