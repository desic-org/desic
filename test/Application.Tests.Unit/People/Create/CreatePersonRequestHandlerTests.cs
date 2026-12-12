using AwesomeAssertions;
using Desic.Application.Common.Interfaces;
using Desic.Application.People.Create;
using Desic.Domain.People;
using Desic.Shared.Extensions;
using Microsoft.Extensions.Logging.Abstractions;
using Moq;
using Moq.EntityFrameworkCore;

namespace Desic.Application.Tests.Unit.People.Create;

public class CreatePersonRequestHandlerTests
{
    private readonly Mock<IApplicationDbContext> _dbContext = new();

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Handle_ValidRequest_PersonWithValuesFromTheUserSaved(bool returnRepresentation)
    {
        // arrange
        Person? person = null;
        _dbContext.Setup(x => x.People).ReturnsDbSet(new List<Person>());
        _dbContext.Setup(x => x.People.Add(It.IsAny<Person>())).Callback<Person>(x => person = x);
        _dbContext.Setup(x => x.CreateSequentialGuid()).Returns(1.ToGuid());
        var handler = new CreatePersonRequestHandler(logger: NullLogger<CreatePersonRequestHandler>.Instance, dbContext: _dbContext.Object);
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
}
