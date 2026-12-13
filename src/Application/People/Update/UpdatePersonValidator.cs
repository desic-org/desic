using Desic.Domain.People;
using FluentValidation;

namespace Desic.Application.People.Update;

public class UpdatePersonValidator : AbstractValidator<UpdatePerson>
{
    public UpdatePersonValidator()
    {
        RuleFor(x => x.DisplayName).ValidRequiredName(Person.MaxLengthDisplayName);
        RuleFor(x => x.GivenName).ValidName(Person.MaxLengthGivenName);
        RuleFor(x => x.FamilyName).ValidName(Person.MaxLengthFamilyName);
        RuleFor(x => x.Locale).ValidLocale();
        RuleFor(x => x.TimeZone).ValidTimeZone();
    }
}
