using Desic.Application.People.UpdateContactDetails;
using Desic.Application.Users.Current;
using FluentValidation.TestHelper;

namespace Desic.Application.Tests.Unit.People.UpdateContactDetails;

// the namespace has the name of the type
using UpdateContactDetails = Desic.Application.People.UpdateContactDetails.UpdateContactDetails;

public class UpdateContactDetailsRequestValidatorTests
{
    private readonly UpdateContactDetailsRequestValidator _validator = new();

    [Fact]
    public void Validate_InvalidItems_FailuresKeyedAsInTheBody()
    {
        var result = _validator.TestValidate(Request(new UpdateContactDetails
        {
            EmailAddresses = [new UpdateEmailAddress { Address = "invalid", IsPrimary = true }],
            PhoneNumbers = [new UpdatePhoneNumber { Number = "invalid", IsPrimary = true }, new UpdatePhoneNumber { Number = "+15550100001" }],
        }));

        result.ShouldHaveValidationErrorFor("EmailAddresses[0].Address");
        result.ShouldHaveValidationErrorFor("PhoneNumbers[0].Number");
        result.ShouldNotHaveValidationErrorFor("PhoneNumbers[1].Number");
    }

    [Fact]
    public void Validate_TooManyPrimaries_FailureKeyedByList()
        => _validator.TestValidate(Request(new UpdateContactDetails { EmailAddresses = [new UpdateEmailAddress { Address = "a@x.test", IsPrimary = true }, new UpdateEmailAddress { Address = "b@x.test", IsPrimary = true }], PhoneNumbers = [] })).ShouldHaveValidationErrorFor("EmailAddresses");

    private static UpdateContactDetailsRequest Request(UpdateContactDetails model) => new()
    {
        CurrentUser = new CurrentUser(Id: Guid.CreateVersion7(), Username: "current", Permissions: new HashSet<string>()),
        PersonId = Guid.CreateVersion7(),
        Model = model,
        Version = Guid.CreateVersion7(),
    };
}
