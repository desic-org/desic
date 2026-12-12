using Desic.Application.Common.Models;

namespace Desic.Application.People.Create;

public sealed class CreatePersonResult : CreateResult<PersonModel>
{
    public Guid Version { get; set; }
}
