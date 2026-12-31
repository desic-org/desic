using AwesomeAssertions;
using Desic.Application.Common.Infrastructure;
using Desic.Domain.Common.Extensions;
using Desic.Domain.EntityTypes;
using Desic.Domain.People;
using Desic.Domain.Roles;
using Desic.Domain.UserIdentities;
using Desic.Domain.UserRoles;
using Desic.Domain.Users;
using Desic.Infrastructure.Data;
using Desic.Infrastructure.Data.UserRoles;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;

namespace Desic.Infrastructure.Tests.Unit.Data.UserRoles;

public class AdministratorSeederTests : ApplicationDbContextImSqliteDependencyTests
{
    private const string Issuer = "https://issuer.test/";
    private const string OtherIssuer = "https://other-issuer.test/";
    private const string Subject = "administrator-subject";
    private const string Username = "administrator";

    private readonly EntityType _by = SystemEntityTypes.EntityType.ToEntity();
    private readonly AdministratorSeeder _seeder;

    public AdministratorSeederTests()
    {
        // these need to exist due to foreign key constraints
        var role = SystemRoles.Administrator.ToEntity();
        role.SetCreatedAndModifiedBy(_by, on: DateTime.UtcNow);
        DbContext.EntityTypes.Add(_by);
        DbContext.Roles.Add(role);
        DbContext.SaveChanges();
        _seeder = new AdministratorSeeder(context: DbContext, logger: NullLogger<AdministratorSeeder>.Instance, timeProvider: TimeProvider.System);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)] // e.g. empty environment variables
    public async Task SeedAsync_NotConfigured_NothingAdded(bool emptyValues)
    {
        // act
        var result = await Seed(emptyValues ? NewOptions(issuer: "", subject: "", username: "") : null);

        // assert
        result.Should().BeFalse();
        (await DbContext.Users.WhereNotDeleted().AnyAsync(TestContext.Current.CancellationToken)).Should().BeFalse();
    }

    [Theory]
    [InlineData(null, Subject, Username)]
    [InlineData(Issuer, null, Username)]
    [InlineData(Issuer, Subject, null)]
    [InlineData(Issuer, Subject, "invalid username")]
    public async Task SeedAsync_InvalidConfiguration_ThrowsEvenIfAdministratorExists(string? issuer, string? subject, string? username)
    {
        // arrange
        await AddUser("existing-admin", subject: "existing-subject", administrator: true);

        // act
        var act = () => Seed(NewOptions(issuer: issuer, subject: subject, username: username));

        // assert
        await act.Should().ThrowAsync<InvalidOperationException>().WithMessage("The configured administrator is invalid*");
    }

    [Fact]
    public async Task SeedAsync_LoginNotRegistered_UserWithLoginAndRoleAdded()
    {
        // act
        var result = await Seed(NewOptions());

        // assert
        result.Should().BeTrue();
        var user = await DbContext.Users.WhereNotDeleted().SingleAsync(TestContext.Current.CancellationToken);
        user.Username.Should().Be(Username);
        user.IsActive.Should().BeTrue();
        user.CreatedById.Should().Be(_by.Id);
        var person = await DbContext.People.WhereNotDeleted().SingleAsync(TestContext.Current.CancellationToken);
        person.Id.Should().Be(user.PersonId);
        person.CreatedById.Should().Be(_by.Id);
        person.ModifiedById.Should().Be(_by.Id);
        var identity = await DbContext.UserIdentities.SingleAsync(TestContext.Current.CancellationToken);
        (identity.UserId, identity.Issuer, identity.Subject).Should().Be((user.Id, Issuer, Subject));
        (await AdministratorIds()).Should().Equal(user.Id);
    }

    [Fact]
    public async Task SeedAsync_AdditionalLogins_AllLinkedToSameUser()
    {
        // arrange
        var options = NewOptions();
        options.AdditionalLogins = [new() { Issuer = OtherIssuer, Subject = "other-subject" }, new() { Issuer = Issuer, Subject = Subject }]; // the repeated login is only added once

        // act
        var result = await Seed(options);

        // assert
        result.Should().BeTrue();
        var user = await DbContext.Users.WhereNotDeleted().SingleAsync(TestContext.Current.CancellationToken);
        var identities = await DbContext.UserIdentities.ToListAsync(TestContext.Current.CancellationToken);
        identities.Select(x => (x.UserId, x.Issuer, x.Subject)).Should().BeEquivalentTo([(user.Id, Issuer, Subject), (user.Id, OtherIssuer, "other-subject")]);
        (await AdministratorIds()).Should().Equal(user.Id);
    }

    [Fact]
    public async Task SeedAsync_AdditionalLoginInvalid_ThrowsEvenIfAdministratorExists()
    {
        // arrange
        await AddUser("existing-admin", subject: "existing-subject", administrator: true);
        var options = NewOptions();
        options.AdditionalLogins = [new() { Issuer = OtherIssuer }];

        // act
        var act = () => Seed(options);

        // assert
        await act.Should().ThrowAsync<InvalidOperationException>().WithMessage("The configured administrator is invalid*");
    }

    [Fact]
    public async Task SeedAsync_AdditionalLoginOfAnotherUser_ThrowsAndNothingAdded()
    {
        // arrange
        await AddUser("other-user", subject: "other-subject");
        var options = NewOptions();
        options.AdditionalLogins = [new() { Issuer = Issuer, Subject = "other-subject" }];

        // act
        var act = () => Seed(options);

        // assert
        await act.Should().ThrowAsync<InvalidOperationException>().WithMessage("*belongs to another user*");
        (await AdministratorIds()).Should().BeEmpty();
        (await DbContext.Users.WhereNotDeleted().CountAsync(TestContext.Current.CancellationToken)).Should().Be(1);
    }

    [Fact]
    public async Task SeedAsync_LoginRegistered_ExistingUserGivenRoleAndUsernameKept()
    {
        // arrange
        var userId = await AddUser("chosen-username", subject: Subject);

        // act
        var result = await Seed(NewOptions());

        // assert
        result.Should().BeTrue();
        (await DbContext.Users.WhereNotDeleted().SingleAsync(TestContext.Current.CancellationToken)).Username.Should().Be("chosen-username");
        (await AdministratorIds()).Should().Equal(userId);
    }

    [Fact]
    public async Task SeedAsync_AnotherAdministratorExists_RoleNotGivenBack()
    {
        // arrange
        await AddUser("removed-admin", subject: Subject, administrator: true, roleRemoved: true);
        var otherId = await AddUser("other-admin", subject: "other-subject", administrator: true);

        // act
        var result = await Seed(NewOptions());

        // assert
        result.Should().BeFalse();
        (await AdministratorIds()).Should().Equal(otherId);
    }

    [Theory]
    [InlineData("other-subject", false, false, true)] // role was taken away
    [InlineData("other-subject", true, false, false)] // disabled
    [InlineData("other-subject", false, true, false)] // deleted
    [InlineData(null, false, false, false)] // can't sign in
    public async Task SeedAsync_OtherAdministratorsHaveNoAccess_ConfiguredAdministratorAdded(string? otherSubject, bool disabled, bool deleted, bool roleRemoved)
    {
        // arrange
        await AddUser("other-admin", subject: otherSubject, administrator: true, disabled: disabled, deleted: deleted, roleRemoved: roleRemoved);

        // act
        var result = await Seed(NewOptions());

        // assert
        result.Should().BeTrue();
        var user = await DbContext.Users.WhereNotDeleted().SingleAsync(x => x.Username == Username, TestContext.Current.CancellationToken);
        (await AdministratorIds()).Should().Contain(user.Id);
    }

    [Theory]
    [InlineData(true, false)]
    [InlineData(false, true)]
    public async Task SeedAsync_LoginOfDisabledOrDeletedUser_ThrowsAndNothingAdded(bool disabled, bool deleted)
    {
        // arrange
        await AddUser("no-access", subject: Subject, disabled: disabled, deleted: deleted);

        // act
        var act = () => Seed(NewOptions());

        // assert
        await act.Should().ThrowAsync<InvalidOperationException>().WithMessage("*disabled or deleted user*");
        (await AdministratorIds()).Should().BeEmpty();
    }

    [Theory]
    [InlineData(null, false)]
    [InlineData("other-subject", false)]
    [InlineData("other-subject", true)] // usernames stay reserved
    public async Task SeedAsync_UsernameOfUserWithDifferentLogin_ThrowsAndNothingAdded(string? otherSubject, bool deleted)
    {
        // arrange
        await AddUser(Username, subject: otherSubject, deleted: deleted);

        // act
        var act = () => Seed(NewOptions());

        // assert
        await act.Should().ThrowAsync<InvalidOperationException>().WithMessage("*different login*");
        (await AdministratorIds()).Should().BeEmpty();
        (await DbContext.Users.IncludingDeletedUnchecked().CountAsync(TestContext.Current.CancellationToken)).Should().Be(1);
    }

    private Task<bool> Seed(SeedApplicationDatabaseAdministratorOptions? options) => _seeder.SeedAsync(options: options, by: _by, cancellationToken: TestContext.Current.CancellationToken);

    private static SeedApplicationDatabaseAdministratorOptions NewOptions(string? issuer = Issuer, string? subject = Subject, string? username = Username) => new() { Issuer = issuer, Subject = subject, Username = username };

    private Task<List<Guid>> AdministratorIds() => DbContext.UserRoles.WhereNotDeleted().Where(x => x.RoleId == SystemRoles.Administrator.Id).Select(x => x.UserId).ToListAsync(TestContext.Current.CancellationToken);

    private async Task<Guid> AddUser(string username, string? subject, bool administrator = false, bool disabled = false, bool deleted = false, bool roleRemoved = false)
    {
        var now = DateTime.UtcNow;
        var person = new Person { Id = DbContext.CreateSequentialGuid() };
        person.SetCreatedAndModifiedBy(_by, on: now);
        if (deleted) person.SetDeletedBy(_by, on: now);
        DbContext.People.Add(person);
        var user = new User { Id = DbContext.CreateSequentialGuid(), IsActive = !disabled, Username = username, PersonId = person.Id };
        user.SetCreatedAndModifiedBy(_by, on: now);
        if (deleted) user.SetDeletedBy(_by, on: now);
        DbContext.Users.Add(user);
        if (subject != null)
        {
            var identity = new UserIdentity { Id = DbContext.CreateSequentialGuid(), Issuer = Issuer, Subject = subject, UserId = user.Id };
            identity.SetCreatedBy(_by, on: now);
            DbContext.UserIdentities.Add(identity);
        }
        if (administrator)
        {
            var userRole = new UserRole { Id = DbContext.CreateSequentialGuid(), RoleId = SystemRoles.Administrator.Id, UserId = user.Id };
            userRole.SetCreatedAndModifiedBy(_by, on: now);
            if (roleRemoved) userRole.SetDeletedBy(_by, on: now);
            DbContext.UserRoles.Add(userRole);
        }
        await DbContext.SaveChangesAsync(TestContext.Current.CancellationToken);
        DbContext.ChangeTracker.Clear();
        return user.Id;
    }
}
