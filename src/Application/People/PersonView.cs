using Desic.Application.Common.Models;
using Desic.Domain.People;

namespace Desic.Application.People;

/// <summary>A person in a list, with only the names.</summary>
public class PersonView : SoftDeletableModel
{
    public PersonView() : base() { }
    public PersonView(Person entity) : base(entity) { }
    public string? DisplayName { get; set; }
    public string? FamilyName { get; set; }
    public string? GivenName { get; set; }
    /// <summary>The id of the user of this person. Only there if the person has a user.</summary>
    public Guid? UserId { get; set; }
}
