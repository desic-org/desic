using AwesomeAssertions;
using Desic.Application.Common.Infrastructure;
using Desic.Application.Common.Interfaces;
using Desic.Domain.Common.Extensions;
using Desic.Domain.Common.Interfaces;
using Desic.Domain.EmailAddresses;
using Desic.Domain.Labels;
using Desic.Domain.People;
using Desic.Domain.PhoneNumbers;
using Desic.Domain.RolePermissions;
using Desic.Domain.Roles;
using Desic.Domain.Tags;
using Desic.Domain.UserIdentities;
using Desic.Infrastructure.Data;
using Desic.Infrastructure.Data.Interceptors;
using Desic.Infrastructure.Data.TestData.Users;
using Desic.Shared.Extensions;
using Microsoft.EntityFrameworkCore;

namespace Desic.Infrastructure.Tests.Unit.Data.Interceptors;

public class AuditingInterceptorTests
{
    private static readonly DateTime Now = new(2030, 6, 15, 12, 0, 0, DateTimeKind.Utc);
    private static readonly DateTime ExplicitOn = new(2000, 1, 1, 0, 0, 0, DateTimeKind.Utc);
    private static readonly IReadOnlyMinimalEntity CurrentActor = TestUsers.User01Active; // differs from the explicit "by" (System label) below
    private static readonly IReadOnlyMinimalEntity ExplicitBy = SystemLabels.System;

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task SaveChanges_AddedEntityWithoutAuditValues_CreatedAndModifiedSetToCurrentActorAndNow(bool useAsync)
    {
        // arrange
        await using var context = NewContext();
        var tag = new Tag { Id = 1.ToGuid(), Name = "name" };
        context.Tags.Add(tag);

        // act
        await SaveChanges(context, useAsync);

        // assert
        AssertCreated(tag, CurrentActor, Now);
        AssertModified(tag, CurrentActor, Now);
    }

    [Fact]
    public async Task SaveChanges_AddedEntityWithExplicitAuditValues_AuditValuesUnchanged()
    {
        // arrange
        await using var context = NewContext();
        var tag = new Tag { Id = 1.ToGuid(), Name = "name" };
        tag.SetCreatedAndModifiedBy(ExplicitBy, on: ExplicitOn);
        context.Tags.Add(tag);

        // act
        await context.SaveChangesAsync(TestContext.Current.CancellationToken);

        // assert
        AssertCreated(tag, ExplicitBy, ExplicitOn);
        AssertModified(tag, ExplicitBy, ExplicitOn);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task SaveChanges_ModifiedEntityWithoutExplicitModifiedValues_ModifiedSetToCurrentActorAndNowCreatedUnchanged(bool useAsync)
    {
        // arrange
        await using var context = NewContext();
        var tag = await AddTagWithExplicitAuditValues(context);
        tag.Name = "changed";

        // act
        await SaveChanges(context, useAsync);

        // assert
        AssertCreated(tag, ExplicitBy, ExplicitOn);
        AssertModified(tag, CurrentActor, Now);
    }

    [Fact]
    public async Task SaveChanges_ModifiedEntityWithExplicitModifiedValues_AuditValuesUnchanged()
    {
        // arrange
        var explicitModifiedOn = ExplicitOn.AddDays(1);
        await using var context = NewContext();
        var tag = await AddTagWithExplicitAuditValues(context);
        tag.Name = "changed";
        tag.SetModifiedBy(ExplicitBy, on: explicitModifiedOn);

        // act
        await context.SaveChangesAsync(TestContext.Current.CancellationToken);

        // assert
        AssertCreated(tag, ExplicitBy, ExplicitOn);
        AssertModified(tag, ExplicitBy, explicitModifiedOn);
    }

    [Fact]
    public async Task SaveChanges_UnchangedEntity_AuditValuesUnchanged()
    {
        // arrange
        await using var context = NewContext();
        var tag = await AddTagWithExplicitAuditValues(context);

        // act
        await context.SaveChangesAsync(TestContext.Current.CancellationToken);

        // assert
        AssertCreated(tag, ExplicitBy, ExplicitOn);
        AssertModified(tag, ExplicitBy, ExplicitOn);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task SaveChanges_RemovedSoftDeletableEntity_SoftDeletedByCurrentActorAndNow(bool useAsync)
    {
        // arrange
        await using var context = NewContext();
        context.Roles.Remove(await AddRole(context));

        // act
        await SaveChanges(context, useAsync);

        // assert
        var role = await GetRole(context);
        role.Name.Should().Be("name");
        AssertCreated(role, ExplicitBy, ExplicitOn);
        AssertModified(role, CurrentActor, Now);
        AssertDeleted(role, CurrentActor, Now);
    }

    [Fact]
    public async Task SaveChanges_RemovedSoftDeletableEntityWithExplicitValues_ExplicitValuesKept()
    {
        // arrange
        var explicitDeletedOn = ExplicitOn.AddDays(1);
        await using var context = NewContext();
        var role = await AddRole(context);
        role.SetDeletedAndModifiedBy(ExplicitBy, on: explicitDeletedOn);
        context.Roles.Remove(role);

        // act
        await context.SaveChangesAsync(TestContext.Current.CancellationToken);

        // assert
        role = await GetRole(context);
        AssertModified(role, ExplicitBy, explicitDeletedOn);
        AssertDeleted(role, ExplicitBy, explicitDeletedOn);
    }

    [Fact]
    public async Task SaveChanges_RemovedEntityAlreadySoftDeleted_FirstDeletionKept()
    {
        // arrange
        await using var context = NewContext();
        context.Roles.Remove(await AddRole(context, deleted: true));

        // act
        await context.SaveChangesAsync(TestContext.Current.CancellationToken);

        // assert
        var role = await GetRole(context);
        AssertModified(role, ExplicitBy, ExplicitOn);
        AssertDeleted(role, ExplicitBy, ExplicitOn);
    }

    [Fact]
    public async Task SaveChanges_RemovedEntityOnlyKnownById_OtherValuesKept()
    {
        // arrange
        await using var context = NewContext();
        var added = await AddRole(context);
        context.ChangeTracker.Clear();
        context.Roles.Remove(new Role { Id = added.Id, Name = "", Version = added.Version });

        // act
        await context.SaveChangesAsync(TestContext.Current.CancellationToken);

        // assert
        var role = await GetRole(context);
        role.Name.Should().Be("name");
        AssertCreated(role, ExplicitBy, ExplicitOn);
        AssertDeleted(role, CurrentActor, Now);
    }

    [Fact]
    public async Task SaveChanges_RemovedEntityWithoutSoftDelete_ReallyDeleted()
    {
        // arrange
        await using var context = NewContext();
        context.UserIdentities.Add(new UserIdentity { Id = 1.ToGuid(), Issuer = "issuer", Subject = "subject", UserId = 2.ToGuid() });
        await context.SaveChangesAsync(TestContext.Current.CancellationToken);
        context.UserIdentities.Remove(await context.UserIdentities.AsTracking().SingleAsync(TestContext.Current.CancellationToken));

        // act
        await context.SaveChangesAsync(TestContext.Current.CancellationToken);

        // assert
        (await context.UserIdentities.AnyAsync(TestContext.Current.CancellationToken)).Should().BeFalse();
    }

    [Fact]
    public async Task SaveChanges_VersionedEntity_NewVersionWheneverSaved()
    {
        // arrange
        await using var context = NewContext();
        var user = TestUsers.User04Active; // has explicit audit values, which make no difference
        List<Guid> versions = [user.Version];

        // act
        context.Users.Add(user);
        await Save();
        user.Username = "changed";
        await Save();
        context.Users.Remove(user);
        await Save();

        // assert
        versions.Should().HaveCount(4).And.OnlyHaveUniqueItems();
        context.ChangeTracker.Clear();
        (await context.Users.IncludingDeletedUnchecked().SingleAsync(x => x.Id == user.Id, TestContext.Current.CancellationToken)).Version.Should().Be(versions[^1]);

        async Task Save()
        {
            await context.SaveChangesAsync(TestContext.Current.CancellationToken);
            versions.Add(user.Version);
        }
    }

    [Fact]
    public async Task SaveChanges_UnchangedVersionedEntity_VersionKept()
    {
        // arrange
        await using var context = NewContext();
        var user = TestUsers.User04Active;
        context.Users.Add(user);
        await context.SaveChangesAsync(TestContext.Current.CancellationToken);
        var version = user.Version;

        // act
        await context.SaveChangesAsync(TestContext.Current.CancellationToken);

        // assert
        user.Version.Should().Be(version);
    }

    [Fact]
    public async Task SaveChanges_AddedEmailAddressWithAddedPerson_Saved()
    {
        // arrange
        await using var context = NewContext();
        var person = new Person { Id = 1.ToGuid() };
        context.People.Add(person);
        context.EmailAddresses.Add(new EmailAddress { Id = 2.ToGuid(), PersonId = person.Id, Address = "a@b" });

        // act
        await context.SaveChangesAsync(TestContext.Current.CancellationToken);

        // assert
        (await context.EmailAddresses.WhereNotDeleted().CountAsync(TestContext.Current.CancellationToken)).Should().Be(1);
    }

    [Fact]
    public async Task SaveChanges_ModifiedEmailAddressOfUnchangedPerson_Throws()
    {
        // arrange
        await using var context = NewContext();
        var (_, email, _) = await AddPersonWithDetails(context);
        email.Address = "changed@b";

        // act
        var act = () => context.SaveChangesAsync(TestContext.Current.CancellationToken);

        // assert
        (await act.Should().ThrowAsync<InvalidOperationException>()).WithMessage("*can only be saved together with a change to its person*");
    }

    [Fact]
    public async Task SaveChanges_RemovedPhoneNumberWithModifiedPerson_Saved()
    {
        // arrange
        await using var context = NewContext();
        var (person, _, phone) = await AddPersonWithDetails(context);
        person.DisplayName = "changed";
        context.PhoneNumbers.Remove(phone);

        // act
        await context.SaveChangesAsync(TestContext.Current.CancellationToken);

        // assert
        context.ChangeTracker.Clear();
        (await context.PhoneNumbers.IncludingDeletedUnchecked().SingleAsync(TestContext.Current.CancellationToken)).DeletedOn.Should().Be(Now);
    }

    [Fact]
    public async Task SaveChanges_RemovedPersonAndItsDetails_SoftDeleted()
    {
        // arrange
        await using var context = NewContext();
        var (person, email, phone) = await AddPersonWithDetails(context);
        context.EmailAddresses.Remove(email);
        context.PhoneNumbers.Remove(phone);
        context.People.Remove(person);

        // act
        await context.SaveChangesAsync(TestContext.Current.CancellationToken);

        // assert
        context.ChangeTracker.Clear();
        (await context.People.IncludingDeletedUnchecked().SingleAsync(TestContext.Current.CancellationToken)).DeletedOn.Should().Be(Now);
        (await context.EmailAddresses.IncludingDeletedUnchecked().SingleAsync(TestContext.Current.CancellationToken)).DeletedOn.Should().Be(Now);
        (await context.PhoneNumbers.IncludingDeletedUnchecked().SingleAsync(TestContext.Current.CancellationToken)).DeletedOn.Should().Be(Now);
    }

    [Theory]
    [InlineData(EntityState.Added)]
    [InlineData(EntityState.Modified)]
    [InlineData(EntityState.Deleted)]
    public async Task SaveChanges_RolePermissionOfUnchangedRole_ThrowsAlsoWhenAnotherRoleChanges(EntityState change)
    {
        // arrange
        await using var context = NewContext();
        var (role, permission) = await AddRoleWithPermission(context);
        if (change == EntityState.Added) context.RolePermissions.Add(new RolePermission { Id = 3.ToGuid(), Permission = "other", RoleId = role.Id });
        else if (change == EntityState.Modified) permission.Permission = "other";
        else context.RolePermissions.Remove(permission);
        context.Roles.Add(new Role { Id = 4.ToGuid(), Name = "other" });

        // act
        var act = () => context.SaveChangesAsync(TestContext.Current.CancellationToken);

        // assert
        (await act.Should().ThrowAsync<InvalidOperationException>()).WithMessage($"*can only be saved together with a change to its role {role.Id}*");
    }

    [Fact]
    public async Task SaveChanges_RemovedRolePermissionWithNewVersionOfRole_SavedAndRoleModified()
    {
        // arrange
        await using var context = NewContext();
        var (role, permission) = await AddRoleWithPermission(context);
        var version = role.Version;
        context.RolePermissions.Remove(permission);
        role.Version = Guid.NewGuid();

        // act
        await context.SaveChangesAsync(TestContext.Current.CancellationToken);

        // assert
        role = await GetRole(context);
        role.Version.Should().NotBe(version);
        AssertCreated(role, ExplicitBy, ExplicitOn);
        AssertModified(role, CurrentActor, Now);
        AssertDeleted(await context.RolePermissions.IncludingDeletedUnchecked().SingleAsync(TestContext.Current.CancellationToken), CurrentActor, Now);
    }

    #region helpers
    // returns the person, email address and phone number tracked (unchanged) after they have been saved together
    private static async Task<(Person Person, EmailAddress Email, PhoneNumber Phone)> AddPersonWithDetails(ApplicationDbContext context)
    {
        context.People.Add(new Person { Id = 1.ToGuid() });
        context.EmailAddresses.Add(new EmailAddress { Id = 2.ToGuid(), PersonId = 1.ToGuid(), Address = "a@b" });
        context.PhoneNumbers.Add(new PhoneNumber { Id = 3.ToGuid(), PersonId = 1.ToGuid(), Number = "+12" });
        await context.SaveChangesAsync(TestContext.Current.CancellationToken);
        context.ChangeTracker.Clear();
        return (
            await context.People.WhereNotDeleted().AsTracking().SingleAsync(TestContext.Current.CancellationToken),
            await context.EmailAddresses.WhereNotDeleted().AsTracking().SingleAsync(TestContext.Current.CancellationToken),
            await context.PhoneNumbers.WhereNotDeleted().AsTracking().SingleAsync(TestContext.Current.CancellationToken));
    }

    // returns the role tracked (unchanged) after it has been saved with explicit audit values
    private static async Task<Role> AddRole(ApplicationDbContext context, bool deleted = false)
    {
        var role = new Role { Id = 1.ToGuid(), Name = "name" };
        role.SetCreatedAndModifiedBy(ExplicitBy, on: ExplicitOn);
        if (deleted) role.SetDeletedBy(ExplicitBy, on: ExplicitOn);
        context.Roles.Add(role);
        await context.SaveChangesAsync(TestContext.Current.CancellationToken);
        return role;
    }

    // returns both tracked (unchanged) after they have been saved together
    private static async Task<(Role Role, RolePermission Permission)> AddRoleWithPermission(ApplicationDbContext context)
    {
        context.RolePermissions.Add(new RolePermission { Id = 2.ToGuid(), Permission = "permission", RoleId = 1.ToGuid() });
        var role = await AddRole(context);
        return (role, await context.RolePermissions.WhereNotDeleted().AsTracking().SingleAsync(TestContext.Current.CancellationToken));
    }

    // as stored
    private static async Task<Role> GetRole(ApplicationDbContext context)
    {
        context.ChangeTracker.Clear();
        return await context.Roles.IncludingDeletedUnchecked().SingleAsync(TestContext.Current.CancellationToken);
    }

    private static ApplicationDbContext NewContext()
    {
        var interceptor = new AuditingInterceptor(new FixedCurrentActor(CurrentActor), new FixedTimeProvider(Now));
        var options = new DbContextOptionsBuilder<ApplicationDbContext>()
            .UseInMemoryDatabase(databaseName: Guid.CreateVersion7().ToString()) // unique name ensures isolation between tests
            .AddInterceptors(interceptor)
            .Options;
        var result = new ApplicationDbContext(options);
        result.Database.EnsureCreated();
        return result;
    }

    // returns the tag tracked (unchanged) after it has been saved with explicit audit values and reloaded
    private static async Task<Tag> AddTagWithExplicitAuditValues(ApplicationDbContext context)
    {
        var tag = new Tag { Id = 1.ToGuid(), Name = "name" };
        tag.SetCreatedAndModifiedBy(ExplicitBy, on: ExplicitOn);
        context.Tags.Add(tag);
        await context.SaveChangesAsync(TestContext.Current.CancellationToken);
        context.ChangeTracker.Clear();
        return await context.Tags.WhereNotDeleted().AsTracking().SingleAsync(x => x.Id == tag.Id, TestContext.Current.CancellationToken);
    }

    private static async Task SaveChanges(ApplicationDbContext context, bool useAsync)
    {
        if (useAsync) await context.SaveChangesAsync(TestContext.Current.CancellationToken);
#pragma warning disable S6966 // the interceptor handles both, so this needs the synchronous method
        else context.SaveChanges();
#pragma warning restore S6966
    }

    private static void AssertCreated(ICreatable item, IReadOnlyMinimalEntity by, DateTime on)
    {
        item.CreatedById.Should().Be(by.Id);
        item.CreatedByName.Should().Be((by as IReadOnlyNameable)?.Name);
        item.CreatedByTypeId.Should().Be(by.SystemEntityType.Id);
        item.CreatedOn.Should().Be(on);
    }

    private static void AssertDeleted(ISoftDeletable item, IReadOnlyMinimalEntity by, DateTime on)
    {
        item.DeletedById.Should().Be(by.Id);
        item.DeletedByName.Should().Be((by as IReadOnlyNameable)?.Name);
        item.DeletedByTypeId.Should().Be(by.SystemEntityType.Id);
        item.DeletedOn.Should().Be(on);
    }

    private static void AssertModified(IModifiable item, IReadOnlyMinimalEntity by, DateTime on)
    {
        item.ModifiedById.Should().Be(by.Id);
        item.ModifiedByName.Should().Be((by as IReadOnlyNameable)?.Name);
        item.ModifiedByTypeId.Should().Be(by.SystemEntityType.Id);
        item.ModifiedOn.Should().Be(on);
    }

    private sealed class FixedCurrentActor(IReadOnlyMinimalEntity actor) : ICurrentActor
    {
        public IReadOnlyMinimalEntity Actor { get; } = actor;
    }

    private sealed class FixedTimeProvider(DateTime utcNow) : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => new(utcNow);
    }
    #endregion
}
