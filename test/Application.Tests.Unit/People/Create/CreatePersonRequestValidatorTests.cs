using AwesomeAssertions;
using Desic.Application.People.Create;
using FluentValidation.TestHelper;

namespace Desic.Application.Tests.Unit.People.Create;

public class CreatePersonRequestValidatorTests
{
    [Fact]
    public void Validate_InvalidDisplayName_ValidationErrorKeyedByModelPropertyName()
    {
        var result = new CreatePersonRequestValidator().TestValidate(new CreatePersonRequest { Model = new CreatePerson { DisplayName = " " } });

        result.ShouldHaveValidationErrorFor(nameof(CreatePerson.DisplayName)); // keyed as in the request body (not "Model.DisplayName")
    }

    [Fact]
    public void ToString_Values_DoNotContainThePersonalData()
    {
        var model = new CreatePerson { DisplayName = "Secret Display", GivenName = "Secret Given", FamilyName = "Secret Family", Locale = "xx-SECRET", TimeZone = "Secret/Zone" };

        model.ToString().Should().NotContainAny("Secret").And.Contain("DisplayName = set");
        new CreatePersonRequest { Model = model }.ToString().Should().NotContainAny("Secret"); // as logged by the logging behavior
        new CreatePerson { DisplayName = "Secret Display" }.ToString().Should().Contain("GivenName = not set");
    }
}
