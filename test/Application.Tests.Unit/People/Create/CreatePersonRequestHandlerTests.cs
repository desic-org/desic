using AwesomeAssertions;
using Desic.Application.CldrLocales;
using Desic.Application.Common;
using Desic.Application.Common.Interfaces;
using Desic.Application.People.Create;
using Desic.Domain.IanaTimeZones;
using Desic.Domain.People;
using Desic.Shared.Extensions;
using Microsoft.Extensions.Logging.Abstractions;
using Moq;
using Moq.EntityFrameworkCore;

namespace Desic.Application.Tests.Unit.People.Create;

public class CreatePersonRequestHandlerTests
{
    private readonly Mock<IApplicationDbContext> _dbContext = new();
    private readonly Mock<ICldrLocales> _locales = new();

    public CreatePersonRequestHandlerTests()
    {
        _dbContext.Setup(x => x.People).ReturnsDbSet(new List<Person>());
        _dbContext.Setup(x => x.IanaTimeZones).ReturnsDbSet([new IanaTimeZone { Name = "Europe/Amsterdam" }, new IanaTimeZone { Name = "UTC" }]);
        _locales.Setup(x => x.Contains(It.IsIn("en-US", "nl-NL"))).Returns(true);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Handle_ValidRequest_PersonWithValuesFromTheUserSaved(bool returnRepresentation)
    {
        // arrange
        Person? person = null;
        _dbContext.Setup(x => x.People.Add(It.IsAny<Person>())).Callback<Person>(x => person = x);
        _dbContext.Setup(x => x.CreateSequentialGuid()).Returns(1.ToGuid());
        var handler = new CreatePersonRequestHandler(logger: NullLogger<CreatePersonRequestHandler>.Instance, dbContext: _dbContext.Object, locales: _locales.Object);
        var request = new CreatePersonRequest { Model = new CreatePerson { DisplayName = "Ann Smith", GivenName = "Ann", FamilyName = "Smith", Locale = "en-US", TimeZone = "UTC" }, ReturnRepresentation = returnRepresentation };

        // act
        var result = await handler.Handle(request, TestContext.Current.CancellationToken);

        // assert
        result.IsSuccess.Should().BeTrue();
        result.Value.Id.Should().Be(1.ToGuid());
        _dbContext.Verify(x => x.SaveChangesAsync(It.IsAny<CancellationToken>()), Times.Once());
        person.Should().NotBeNull();
        person.Id.Should().Be(1.ToGuid());
        person.DisplayName.Should().Be("Ann Smith");
        person.GivenName.Should().Be("Ann");
        person.FamilyName.Should().Be("Smith");
        person.Locale.Should().Be("en-US");
        person.TimeZone.Should().Be("UTC");
        new[] { person.DisplayNameSource, person.GivenNameSource, person.FamilyNameSource, person.LocaleSource, person.TimeZoneSource }.Should().AllBeEquivalentTo(ValueSource.User);
        if (!returnRepresentation)
        {
            result.Value.Model.Should().BeNull();
            return;
        }

        result.Value.Model.Should().NotBeNull();
        result.Value.Model.DisplayName.Should().Be("Ann Smith");
        result.Value.Model.UserId.Should().BeNull();
        result.Value.Model.EmailAddresses.Should().BeNull();
        result.Value.Model.PhoneNumbers.Should().BeNull();
    }

    [Theory]
    [InlineData(null, null)]
    [InlineData("nl-NL", "Europe/Amsterdam")]
    [InlineData("xx-XX", null, nameof(CreatePerson.Locale))]
    [InlineData("nl-nl", null, nameof(CreatePerson.Locale))] // other capitals
    [InlineData(null, "Europe/Nowhere", nameof(CreatePerson.TimeZone))]
    [InlineData(null, "europe/amsterdam", nameof(CreatePerson.TimeZone))]
    [InlineData("xx-XX", "Europe/Nowhere", nameof(CreatePerson.Locale), nameof(CreatePerson.TimeZone))] // both errors at once
    public async Task Handle_LocaleAndTimeZone_OnlyKnownValuesSaved(string? locale, string? timeZone, params string[] expectedKeys)
    {
        // arrange
        var handler = new CreatePersonRequestHandler(logger: NullLogger<CreatePersonRequestHandler>.Instance, dbContext: _dbContext.Object, locales: _locales.Object);

        // act
        var result = await handler.Handle(new CreatePersonRequest { Model = new CreatePerson { DisplayName = "Ann", Locale = locale, TimeZone = timeZone } }, TestContext.Current.CancellationToken);

        // assert
        result.IsSuccess.Should().Be(expectedKeys.Length == 0);
        if (expectedKeys.Length > 0) result.Error.Should().BeOfType<ValidationError>().Which.Failures.Keys.Should().Equal(expectedKeys);
        _dbContext.Verify(x => x.SaveChangesAsync(It.IsAny<CancellationToken>()), expectedKeys.Length == 0 ? Times.Once() : Times.Never());
    }
}
