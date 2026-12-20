using Desic.Application.Common.Models;
using Desic.Domain.People;

namespace Desic.Application.People;

public class PersonView : ModifiableModel
{
    public PersonView() : base() { }
    public PersonView(Person entity) : base(entity) { }
    public string? DisplayName { get; set; }
    public string? FamilyName { get; set; }
    public string? GivenName { get; set; }
    public Guid? UserId { get; set; }
}
