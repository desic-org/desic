using Desic.Domain.People;
using FluentValidation;

namespace Desic.Application.People.UpdateContactDetails;

public class UpdateContactDetailsValidator : AbstractValidator<UpdateContactDetails>
{
    public UpdateContactDetailsValidator()
    {
        // the list rules stop at the first failure, and the rules for the items only run for a list that is not too long: every failing item adds a failure,
        // so a very long list would otherwise cost far more to validate and to report than to send
        RuleFor(x => x.EmailAddresses).Cascade(CascadeMode.Stop)
            .Must(x => x.Count <= Person.MaxEmailAddresses).WithMessage($"A person has at most {Person.MaxEmailAddresses} email addresses")
            .Must(x => HasNoDuplicates(x.Select(i => i?.Address), StringComparer.OrdinalIgnoreCase)).WithMessage("An email address can only be in the list once, whatever the case")
            .Must(x => HasOnePrimary(x.Select(i => i?.IsPrimary == true))).WithMessage("Exactly one email address must be the primary one");
        RuleForEach(x => x.EmailAddresses).NotNull().SetValidator(new UpdateEmailAddressValidator()).When(x => x.EmailAddresses.Count <= Person.MaxEmailAddresses);

        RuleFor(x => x.PhoneNumbers).Cascade(CascadeMode.Stop)
            .Must(x => x.Count <= Person.MaxPhoneNumbers).WithMessage($"A person has at most {Person.MaxPhoneNumbers} phone numbers")
            .Must(x => HasNoDuplicates(x.Select(i => i?.Number), StringComparer.Ordinal)).WithMessage("A phone number can only be in the list once")
            .Must(x => HasOnePrimary(x.Select(i => i?.IsPrimary == true))).WithMessage("Exactly one phone number must be the primary one");
        RuleForEach(x => x.PhoneNumbers).NotNull().SetValidator(new UpdatePhoneNumberValidator()).When(x => x.PhoneNumbers.Count <= Person.MaxPhoneNumbers);
    }

    private static bool HasNoDuplicates(IEnumerable<string?> values, StringComparer comparer)
    {
        var seen = new HashSet<string>(comparer);
        return values.OfType<string>().All(seen.Add);
    }

    // an empty list has none
    private static bool HasOnePrimary(IEnumerable<bool> isPrimary)
    {
        var flags = isPrimary.ToList();
        return flags.Count == 0 || flags.Count(x => x) == 1;
    }
}
