using AwesomeAssertions;
using Desic.Application.Authorization;
using Desic.Application.Common;
using Desic.Application.Common.Interfaces;
using Desic.Application.Users.Current;
using Desic.Application.Users.Delete;
using Desic.Domain.Authorization;
using Desic.Domain.EmailAddresses;
using Desic.Domain.People;
using Desic.Domain.PhoneNumbers;
using Desic.Domain.Roles;
using Desic.Domain.UserIdentities;
using Desic.Domain.UserRoles;
using Desic.Domain.Users;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using Moq;
using Moq.EntityFrameworkCore;

namespace Desic.Application.Tests.Unit.Users.Delete;

public class DeleteUserRequestHandlerTests
{
    private readonly Mock<IApplicationDbContext> _dbContext = new();
    private readonly List<EmailAddress> _emailAddresses = [];
    private readonly List<Person> _people = [];
    private readonly List<PhoneNumber> _phoneNumbers = [];
    private readonly List<UserIdentity> _userIdentities = [];
    private readonly List<UserRole> _userRoles = [];
    private readonly List<User> _users = [];

    public DeleteUserRequestHandlerTests()
    {
        _dbContext.Setup(x => x.EmailAddresses).ReturnsDbSet(_emailAddresses);
        _dbContext.Setup(x => x.People).ReturnsDbSet(_people);
        _dbContext.Setup(x => x.PhoneNumbers).ReturnsDbSet(_phoneNumbers);
        _dbContext.Setup(x => x.UserIdentities).ReturnsDbSet(_userIdentities);
        _dbContext.Setup(x => x.UserRoles).ReturnsDbSet(_userRoles);
        _dbContext.Setup(x => x.Users).ReturnsDbSet(_users);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Handle_UserExists_Removed(bool isActive)
    {
        // arrange
        var user = AddUser(isActive: isActive);

        // act
        var result = await Handle(user.Id); // there is no administrator, which doesn't matter for other users

        // assert
        result.IsSuccess.Should().BeTrue();
        VerifyRemoved(user, Times.Once());
    }

    [Fact]
    public async Task Handle_UserExists_PersonAndRowsOfOthersKeptAndEverythingRemovedBeforeTheSingleSave()
    {
        // arrange
        var user = AddUser();
        var other = AddUser();
        var calls = new List<string>();
        _dbContext.Setup(x => x.Users.Remove(It.IsAny<User>())).Callback(() => calls.Add("user"));
        _dbContext.Setup(x => x.People.Remove(It.IsAny<Person>())).Callback(() => calls.Add("person"));
        _dbContext.Setup(x => x.EmailAddresses.Remove(It.IsAny<EmailAddress>())).Callback(() => calls.Add("email"));
        _dbContext.Setup(x => x.PhoneNumbers.Remove(It.IsAny<PhoneNumber>())).Callback(() => calls.Add("phone"));
        _dbContext.Setup(x => x.SaveChangesAsync(It.IsAny<CancellationToken>())).Callback(() => calls.Add("save")).ReturnsAsync(1);

        // act
        (await Handle(user.Id)).IsSuccess.Should().BeTrue();

        // assert
        calls.Should().HaveCount(5).And.EndWith("save").And.BeEquivalentTo("user", "person", "email", "phone", "save");
        _dbContext.Verify(x => x.People.Remove(_people.Single(p => p.Id == other.PersonId)), Times.Never());
        _dbContext.Verify(x => x.EmailAddresses.Remove(_emailAddresses.Single(e => e.PersonId == other.PersonId)), Times.Never());
        _dbContext.Verify(x => x.PhoneNumbers.Remove(_phoneNumbers.Single(e => e.PersonId == other.PersonId)), Times.Never());
    }

    [Fact]
    public async Task Handle_UserDoesNotExist_NotFoundError() => (await Handle(Guid.CreateVersion7())).Error.Should().BeOfType<NotFoundError>();

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Handle_UserIsAdministrator_OnlyAllowedForAdministrators(bool byAdministrator)
    {
        // arrange
        AddUser(isAdministrator: true); // so the user is not the last one
        var user = AddUser(isAdministrator: true);

        // act
        var result = await Handle(user.Id, byAdministrator);

        // assert
        result.IsSuccess.Should().Be(byAdministrator);
        if (!byAdministrator) result.Error.Should().BeOfType<PermissionRequiredError>();
        VerifyRemoved(user, byAdministrator ? Times.Once() : Times.Never());
    }

    [Fact]
    public async Task Handle_OtherAdministratorCantSignIn_ConflictError()
    {
        // arrange
        var user = AddUser(isAdministrator: true);
        AddUser(isActive: false, isAdministrator: true);

        // act and assert
        (await Handle(user.Id, byAdministrator: true)).Error.Should().BeOfType<ConflictError>().Which.Reason.Should().Be(ConflictReason.LastAdministrator);
        VerifyRemoved(user, Times.Never());
    }

    [Fact]
    public async Task Handle_ChangedByConcurrentRequestBeforeSaving_ConflictError()
    {
        var user = AddUser();
        _dbContext.Setup(x => x.SaveChangesAsync(It.IsAny<CancellationToken>())).ThrowsAsync(new DbUpdateConcurrencyException());
        (await Handle(user.Id)).Error.Should().BeOfType<ConflictError>().Which.Reason.Should().Be(ConflictReason.ChangedConcurrently);
    }

    private User AddUser(bool isActive = true, bool isAdministrator = false)
    {
        var person = new Person { Id = Guid.CreateVersion7() };
        _people.Add(person);
        _emailAddresses.Add(new EmailAddress { Id = Guid.CreateVersion7(), PersonId = person.Id, Address = "a@example.com" });
        _phoneNumbers.Add(new PhoneNumber { Id = Guid.CreateVersion7(), PersonId = person.Id, Number = "+31612345678" });
        var user = new User { PersonId = person.Id, Id = Guid.CreateVersion7(), IsActive = isActive, Username = "username" };
        _users.Add(user);
        _userIdentities.Add(new UserIdentity { Issuer = "issuer", Subject = $"{user.Id}", UserId = user.Id });
        if (isAdministrator) _userRoles.Add(new UserRole { RoleId = SystemRoles.Administrator.Id, UserId = user.Id });
        return user;
    }

    private Task<Result<Success>> Handle(Guid id, bool byAdministrator = false)
    {
        var currentUser = new CurrentUser(Id: Guid.CreateVersion7(), Username: "current", Permissions: Permissions.All) { IsAdministrator = byAdministrator };
        return new DeleteUserRequestHandler(NullLogger<DeleteUserRequestHandler>.Instance, _dbContext.Object).Handle(new DeleteUserRequest { CurrentUser = currentUser, Id = id }, TestContext.Current.CancellationToken);
    }

    private void VerifyRemoved(User user, Times times)
    {
        var person = _people.Single(x => x.Id == user.PersonId);
        _dbContext.Verify(x => x.Users.Remove(user), times);
        _dbContext.Verify(x => x.People.Remove(person), times);
        foreach (var emailAddress in _emailAddresses.Where(x => x.PersonId == person.Id)) _dbContext.Verify(x => x.EmailAddresses.Remove(emailAddress), times);
        foreach (var phoneNumber in _phoneNumbers.Where(x => x.PersonId == person.Id)) _dbContext.Verify(x => x.PhoneNumbers.Remove(phoneNumber), times);
        _dbContext.Verify(x => x.SaveChangesAsync(It.IsAny<CancellationToken>()), times);
    }
}
