using AwesomeAssertions;
using Desic.Application.Authorization;
using Desic.Application.Common;
using Desic.Application.Common.Interfaces;
using Desic.Application.People.Get;
using Desic.Application.Users.Current;
using Desic.Domain.Authorization;
using Desic.Domain.EmailAddresses;
using Desic.Domain.People;
using Desic.Domain.PhoneNumbers;
using Desic.Domain.Users;
using Desic.Shared.Extensions;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using Moq;
using Moq.EntityFrameworkCore;

namespace Desic.Application.Tests.Unit.People.Get;

public class GetPersonByIdRequestHandlerTests
{
    private readonly ILogger<GetPersonByIdRequestHandler> _logger = NullLogger<GetPersonByIdRequestHandler>.Instance;
    private readonly Mock<IApplicationDbContext> _dbContext = new();
    private readonly Guid PersonId = 1.ToGuid();
    private readonly Guid OwnPersonId = 2.ToGuid();
    private readonly Guid UserId = 3.ToGuid();
    private readonly Guid IdThatDoesNotExist = Guid.AllBitsSet;

    [Fact]
    public async Task Handle_PersonExistsAndCallerCanReadContactDetails_ModelWithUserIdAndOrderedContactDetails()
    {
        // arrange
        Setup();
        var handler = new GetPersonByIdRequestHandler(logger: _logger, dbContext: _dbContext.Object);

        // act
        var result = await handler.Handle(Request(PersonId, Permissions.People.Read, Permissions.People.ReadContactDetails), TestContext.Current.CancellationToken);

        // assert
        result.IsSuccess.Should().BeTrue();
        var model = result.Value;
        model.Id.Should().Be(PersonId);
        model.DisplayName.Should().Be("Display Name");
        model.UserId.Should().Be(UserId);
        model.Version.Should().Be(_version);
        model.EmailAddresses.Should().NotBeNull();
        model.EmailAddresses.Select(x => x.Address).Should().Equal("b@desic.test", "a@desic.test", "c@desic.test"); // primary first, then by value
        model.PhoneNumbers.Should().ContainSingle().Which.Number.Should().Be("+15550100001");
    }

    [Fact]
    public async Task Handle_CallerWithoutContactDetailsPermission_NoEmailAddressesOrPhoneNumbers()
    {
        // arrange
        Setup();
        var handler = new GetPersonByIdRequestHandler(logger: _logger, dbContext: _dbContext.Object);

        // act
        var result = await handler.Handle(Request(PersonId, Permissions.People.Read), TestContext.Current.CancellationToken);

        // assert
        result.IsSuccess.Should().BeTrue();
        result.Value.DisplayName.Should().Be("Display Name");
        result.Value.EmailAddresses.Should().BeNull();
        result.Value.PhoneNumbers.Should().BeNull();
    }

    [Fact]
    public async Task Handle_OwnPersonWithoutAnyPermission_ModelWithContactDetails()
    {
        // arrange
        Setup();
        var handler = new GetPersonByIdRequestHandler(logger: _logger, dbContext: _dbContext.Object);

        // act
        var result = await handler.Handle(Request(OwnPersonId), TestContext.Current.CancellationToken);

        // assert
        result.IsSuccess.Should().BeTrue();
        result.Value.Id.Should().Be(OwnPersonId);
        result.Value.EmailAddresses.Should().ContainSingle().Which.Address.Should().Be("own@desic.test");
        result.Value.PhoneNumbers.Should().BeEmpty();
    }

    [Fact]
    public async Task Handle_OtherPersonWithoutReadPermission_PermissionRequiredError()
    {
        // arrange
        Setup();
        var handler = new GetPersonByIdRequestHandler(logger: _logger, dbContext: _dbContext.Object);

        // act
        var result = await handler.Handle(Request(PersonId, Permissions.People.ReadContactDetails, Permissions.Users.Read), TestContext.Current.CancellationToken);

        // assert
        result.IsFailure.Should().BeTrue();
        result.Error.Should().BeOfType<PermissionRequiredError>();
    }

    [Fact]
    public async Task Handle_PersonDoesNotExist_NotFoundError()
    {
        // arrange
        Setup();
        var handler = new GetPersonByIdRequestHandler(logger: _logger, dbContext: _dbContext.Object);

        // act
        var result = await handler.Handle(Request(IdThatDoesNotExist, Permissions.People.Read, Permissions.People.ReadContactDetails), TestContext.Current.CancellationToken);

        // assert
        result.IsFailure.Should().BeTrue();
        result.Error.Should().BeOfType<NotFoundError>();
    }

    [Fact]
    public async Task Handle_PersonWithoutUserOrNames_ModelWithNulls()
    {
        // arrange
        _dbContext.Setup(x => x.People).ReturnsDbSet([new Person { Id = PersonId }]);
        _dbContext.Setup(x => x.Users).ReturnsDbSet([]);
        _dbContext.Setup(x => x.EmailAddresses).ReturnsDbSet([]);
        _dbContext.Setup(x => x.PhoneNumbers).ReturnsDbSet([]);
        var handler = new GetPersonByIdRequestHandler(logger: _logger, dbContext: _dbContext.Object);

        // act
        var result = await handler.Handle(Request(PersonId, Permissions.People.Read, Permissions.People.ReadContactDetails), TestContext.Current.CancellationToken);

        // assert
        result.Value.UserId.Should().BeNull();
        result.Value.DisplayName.Should().BeNull();
        result.Value.EmailAddresses.Should().BeEmpty();
    }

    private GetPersonByIdRequest Request(Guid id, params string[] permissions)
        => new() { Id = id, CurrentUser = new CurrentUser(Id: Guid.CreateVersion7(), Username: "caller", Permissions: permissions.ToHashSet()) { PersonId = OwnPersonId } };

    private readonly Guid _version = Guid.CreateVersion7();

    private Person DomainPerson() => new() { Id = PersonId, DisplayName = "Display Name", Version = _version };

    private void Setup()
    {
        var person = DomainPerson();
        _dbContext.Setup(x => x.People).ReturnsDbSet([person, new Person { Id = OwnPersonId }]);
        _dbContext.Setup(x => x.Users).ReturnsDbSet([new User { Id = UserId, PersonId = PersonId, Username = "someone" }]);
        _dbContext.Setup(x => x.EmailAddresses).ReturnsDbSet(
        [
            new EmailAddress { PersonId = PersonId, Address = "c@desic.test" },
            new EmailAddress { PersonId = PersonId, Address = "b@desic.test", IsPrimary = true },
            new EmailAddress { PersonId = PersonId, Address = "a@desic.test" },
            new EmailAddress { PersonId = OwnPersonId, Address = "own@desic.test" },
        ]);
        _dbContext.Setup(x => x.PhoneNumbers).ReturnsDbSet([new PhoneNumber { PersonId = PersonId, Number = "+15550100001" }]);
    }
}
