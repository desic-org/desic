using AwesomeAssertions;
using Desic.Application.Common;
using Desic.Application.Common.Interfaces;
using Desic.Application.People.Delete;
using Desic.Domain.EmailAddresses;
using Desic.Domain.People;
using Desic.Domain.PhoneNumbers;
using Desic.Domain.Users;
using Desic.Shared.Extensions;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using Moq;
using Moq.EntityFrameworkCore;

namespace Desic.Application.Tests.Unit.People.Delete;

public class DeletePersonRequestHandlerTests
{
    private readonly Mock<IApplicationDbContext> _dbContext = new();
    private readonly Person _contact = new() { Id = 1.ToGuid() };
    private readonly Person _ofUser = new() { Id = 2.ToGuid() };

    public DeletePersonRequestHandlerTests()
    {
        _dbContext.Setup(x => x.People).ReturnsDbSet([_contact, _ofUser]);
        _dbContext.Setup(x => x.Users).ReturnsDbSet([new User { Id = 3.ToGuid(), PersonId = _ofUser.Id, Username = "someone" }]);
        _dbContext.Setup(x => x.EmailAddresses).ReturnsDbSet([new EmailAddress { PersonId = _contact.Id, Address = "a@example.com" }]);
        _dbContext.Setup(x => x.PhoneNumbers).ReturnsDbSet([new PhoneNumber { PersonId = _contact.Id, Number = "+15550100001" }]);
    }

    [Fact]
    public async Task Handle_ContactWithoutUser_PersonAndRowsRemovedAndSaved()
    {
        (await Handle(_contact.Id)).IsSuccess.Should().BeTrue();

        _dbContext.Verify(x => x.People.Remove(_contact), Times.Once());
        _dbContext.Verify(x => x.EmailAddresses.Remove(It.IsAny<EmailAddress>()), Times.Once());
        _dbContext.Verify(x => x.PhoneNumbers.Remove(It.IsAny<PhoneNumber>()), Times.Once());
        VerifySaved(Times.Once());
    }

    [Fact]
    public async Task Handle_PersonBelongsToUser_ConflictErrorAndNothingRemoved()
    {
        (await Handle(_ofUser.Id)).Error.Should().BeOfType<ConflictError>().Which.Reason.Should().Be(ConflictReason.PersonHasUser);

        _dbContext.Verify(x => x.People.Remove(It.IsAny<Person>()), Times.Never());
        VerifySaved(Times.Never());
    }

    [Fact]
    public async Task Handle_PersonDoesNotExist_NotFoundError()
    {
        (await Handle(4.ToGuid())).Error.Should().BeOfType<NotFoundError>();
        VerifySaved(Times.Never());
    }

    [Fact]
    public async Task Handle_ChangedByConcurrentRequestBeforeSaving_ConflictError()
    {
        _dbContext.Setup(x => x.SaveChangesAsync(It.IsAny<CancellationToken>())).ThrowsAsync(new DbUpdateConcurrencyException());

        (await Handle(_contact.Id)).Error.Should().BeOfType<ConflictError>().Which.Reason.Should().Be(ConflictReason.ChangedConcurrently);
    }

    private Task<Result<Success>> Handle(Guid id)
    {
        var request = new DeletePersonRequest { Id = id };
        return new DeletePersonRequestHandler(logger: NullLogger<DeletePersonRequestHandler>.Instance, dbContext: _dbContext.Object).Handle(request, TestContext.Current.CancellationToken);
    }

    private void VerifySaved(Times times) => _dbContext.Verify(x => x.SaveChangesAsync(It.IsAny<CancellationToken>()), times);
}
