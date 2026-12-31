using AwesomeAssertions;
using Desic.Application.Common;
using Desic.Application.Common.Infrastructure;
using Desic.Application.Common.Interfaces;
using Desic.Application.People.IdentityProvider;
using Desic.Application.Users;
using Desic.Application.Users.Register;
using Desic.Domain.People;
using Desic.Domain.UserIdentities;
using Desic.Domain.Users;
using Desic.Infrastructure.Data.TestData.People;
using Desic.Infrastructure.Data.TestData.Users;
using Desic.Testing.Integration.Db;
using DispatchR;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace Desic.Application.Tests.Integration.Users.Register;

public class RegisterUserRequestHandlerTests(SeededAppDatabase testDatabase) : TestHostDependencyTests(testDatabase), IClassFixture<SeededAppDatabase>
{
    private const string Issuer = "https://issuer.test/";

    [Fact]
    public async Task RegisterUserRequestSend_ValidRequest_UserAndLinkedIdentityCreatedByTheUser()
    {
        // act
        var result = await Send(subject: "valid-subject", username: "register-valid");

        // assert
        result.IsSuccess.Should().BeTrue();
        await using var scope = ServiceProvider.CreateAsyncScope();
        var dbContext = scope.ServiceProvider.GetRequiredService<IApplicationDbContext>();
        var identity = await dbContext.UserIdentities.SingleAsync(x => x.Issuer == Issuer && x.Subject == "valid-subject", TestContext.Current.CancellationToken);
        identity.UserId.Should().Be(result.Value.Id);
        identity.CreatedById.Should().Be(result.Value.Id);
        var user = await dbContext.Users.WhereNotDeleted().SingleAsync(x => x.Id == result.Value.Id, TestContext.Current.CancellationToken);
        user.CreatedById.Should().Be(user.Id);
        user.CreatedByTypeId.Should().Be(User.ClassEntityType.Id); // not the actor from the AuditingInterceptor
        var person = await dbContext.People.WhereNotDeleted().SingleAsync(x => x.Id == user.PersonId, TestContext.Current.CancellationToken);
        person.CreatedById.Should().Be(user.Id);
        person.CreatedByTypeId.Should().Be(User.ClassEntityType.Id);
        person.ModifiedById.Should().Be(user.Id);
    }

    [Fact]
    public async Task RegisterUserRequestSend_ProfileWithValues_PersonAndRowsSavedFromIdentityProvider()
    {
        // arrange
        var profile = IdentityProviderProfile.Create("Ann Smith", "Ann", "Smith", "en-GB", "Europe/London", "Ann@Example.com", true, "+15550100", false, new DateTime(2026, 5, 6, 7, 8, 9, DateTimeKind.Utc));

        // act
        var result = await Send(subject: "profile-subject", username: "register-profile", profile: profile);

        // assert
        result.IsSuccess.Should().BeTrue();
        result.Value.DisplayName.Should().Be("Ann Smith");
        await using var scope = ServiceProvider.CreateAsyncScope();
        var dbContext = scope.ServiceProvider.GetRequiredService<IApplicationDbContext>();
        var identity = await dbContext.UserIdentities.SingleAsync(x => x.Issuer == Issuer && x.Subject == "profile-subject", TestContext.Current.CancellationToken);
        identity.ProfileHash.Should().Be(profile.Hash).And.NotBe(IdentityProviderProfile.Empty.Hash);
        identity.ProfileTokenIssuedOn.Should().Be(profile.TokenIssuedOn);
        var person = await dbContext.People.WhereNotDeleted().SingleAsync(x => x.Id == result.Value.PersonId, TestContext.Current.CancellationToken);
        person.DisplayName.Should().Be("Ann Smith");
        person.DisplayNameSource.Should().Be(ValueSource.IdentityProvider);
        person.GivenName.Should().Be("Ann");
        person.GivenNameSource.Should().Be(ValueSource.IdentityProvider);
        person.FamilyName.Should().Be("Smith");
        person.FamilyNameSource.Should().Be(ValueSource.IdentityProvider);
        person.Locale.Should().Be("en-GB");
        person.LocaleSource.Should().Be(ValueSource.IdentityProvider);
        person.TimeZone.Should().Be("Europe/London");
        person.TimeZoneSource.Should().Be(ValueSource.IdentityProvider);
        person.Version.Should().NotBeEmpty();
        var email = await dbContext.EmailAddresses.WhereNotDeleted().SingleAsync(x => x.PersonId == person.Id, TestContext.Current.CancellationToken);
        email.Address.Should().Be("Ann@Example.com");
        email.IsPrimary.Should().BeTrue();
        email.IsVerified.Should().BeTrue();
        email.Source.Should().Be(ValueSource.IdentityProvider);
        email.CreatedById.Should().Be(result.Value.Id);
        email.ModifiedById.Should().Be(result.Value.Id);
        var phone = await dbContext.PhoneNumbers.WhereNotDeleted().SingleAsync(x => x.PersonId == person.Id, TestContext.Current.CancellationToken);
        phone.Number.Should().Be("+15550100");
        phone.IsPrimary.Should().BeTrue();
        phone.IsVerified.Should().BeFalse();
        phone.Source.Should().Be(ValueSource.IdentityProvider);
        phone.CreatedById.Should().Be(result.Value.Id);
    }

    [Fact]
    public async Task RegisterUserRequestSend_LoginOfSoftDeletedUser_ConflictErrorAndUserNotCreated()
    {
        // arrange
        const string subject = "deleted-user-subject";
        const string username = "register-after-delete";
        await using var scope = ServiceProvider.CreateAsyncScope();
        var dbContext = scope.ServiceProvider.GetRequiredService<IApplicationDbContext>();
        dbContext.UserIdentities.Add(new UserIdentity { Id = dbContext.CreateSequentialGuid(), Issuer = Issuer, Subject = subject, UserId = TestUsers.User03DeletedInactive.Id });
        await dbContext.SaveChangesAsync(TestContext.Current.CancellationToken);

        // act
        var result = await Send(subject: subject, username: username);

        // assert
        result.IsFailure.Should().BeTrue();
        result.Error.Should().BeOfType<ConflictError>();
        (await dbContext.Users.WhereNotDeleted().AnyAsync(x => x.Username == username, TestContext.Current.CancellationToken)).Should().BeFalse();
        (await OrphanPeopleCount(dbContext)).Should().Be(0);
    }

    [Fact]
    public async Task RegisterUserRequestSend_ExistingUsernameWithOtherCapitals_ConflictError() // it would look like someone else's
        => (await Send(subject: "other-capitals-subject", username: TestUsers.User01Active.Username.ToUpperInvariant())).Error.Should().BeOfType<ConflictError>();

    [Theory]
    [InlineData(true)] // the same login choosing different usernames
    [InlineData(false)] // different logins choosing the same username
    public async Task RegisterUserRequestSend_ConcurrentConflictingRequests_OneSuccessAndOthersConflictError(bool sameLogin)
    {
        // act
        var results = await Task.WhenAll(Enumerable.Range(0, 5).Select(i => sameLogin
            ? Send(subject: "concurrent-subject", username: $"concurrent-login-{i}", profile: ConcurrentProfile(i))
            : Send(subject: $"concurrent-username-{i}", username: "concurrent-username", profile: ConcurrentProfile(i))));

        // assert
        results.Should().ContainSingle(x => x.IsSuccess);
        results.Where(x => !x.IsSuccess).Should().AllSatisfy(x => x.Error.Should().BeOfType<ConflictError>());
        await using var scope = ServiceProvider.CreateAsyncScope();
        (await OrphanPeopleCount(scope.ServiceProvider.GetRequiredService<IApplicationDbContext>())).Should().Be(0); // the conflicting requests saved neither a user nor a person
        (await OrphanRowCount(scope.ServiceProvider.GetRequiredService<IApplicationDbContext>())).Should().Be(0); // nor the rows of the person
    }

    private async Task<Result<UserModel>> Send(string subject, string username, IdentityProviderProfile? profile = null)
    {
        await using var scope = ServiceProvider.CreateAsyncScope(); // separate scope (and DbContext) per request
        var mediator = scope.ServiceProvider.GetRequiredService<IMediator>();
        var request = new RegisterUserRequest { Identity = new ExternalIdentity(Issuer: Issuer, Subject: subject), Model = new RegisterUser { Username = username }, Profile = profile ?? IdentityProviderProfile.Empty };
        return await mediator.Send(request: request, cancellationToken: TestContext.Current.CancellationToken);
    }

    private static Task<int> OrphanPeopleCount(IApplicationDbContext dbContext)
        => dbContext.People.IncludingDeletedUnchecked().CountAsync(p => !TestPeople.ContactIds.Contains(p.Id) && !dbContext.Users.IncludingDeletedUnchecked().Any(u => u.PersonId == p.Id), TestContext.Current.CancellationToken);

    private static IdentityProviderProfile ConcurrentProfile(int i)
        => IdentityProviderProfile.Create(null, null, null, null, null, $"concurrent-{i}@example.com", true, $"+1555010{i}", true, null);

    private static async Task<int> OrphanRowCount(IApplicationDbContext dbContext)
    {
        var personIds = dbContext.Users.IncludingDeletedUnchecked().Select(u => u.PersonId);
        return await dbContext.EmailAddresses.IncludingDeletedUnchecked().CountAsync(x => !personIds.Contains(x.PersonId) && !TestPeople.ContactIds.Contains(x.PersonId), TestContext.Current.CancellationToken)
            + await dbContext.PhoneNumbers.IncludingDeletedUnchecked().CountAsync(x => !personIds.Contains(x.PersonId) && !TestPeople.ContactIds.Contains(x.PersonId), TestContext.Current.CancellationToken);
    }
}
