using Desic.Application.Common.Models;

namespace Desic.Application.People;

public class PersonView : BaseModel
{
    public required DateTime CreatedOn { get; set; }
    public string? DisplayName { get; set; }
    public string? FamilyName { get; set; }
    public string? GivenName { get; set; }
    public Guid? UserId { get; set; }
}
