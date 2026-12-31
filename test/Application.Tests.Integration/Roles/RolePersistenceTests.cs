using AwesomeAssertions;
using Desic.Application.Common.Infrastructure;
using Desic.Application.Common.Interfaces;
using Desic.Domain.Authorization;
using Desic.Domain.Common.Entities;
using Desic.Domain.RolePermissions;
using Desic.Domain.Roles;
using Desic.Domain.UserPermissions;
using Desic.Domain.UserRoles;
using Desic.Infrastructure.Data.TestData.Users;
using Desic.Testing.Integration.Db;
using EntityFramework.Exceptions.Common;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace Desic.Application.Tests.Integration.Roles;

// the database rules for roles, their permissions, and giving either to users
public class RolePersistenceTests(SeededAppDatabase testDatabase) : TestHostDependencyTests(testDatabase), IClassFixture<SeededAppDatabase>
{
    private static readonly Guid _userId = TestUsers.User01Active.Id;

    [Fact]
    public async Task Roles_SeededDatabase_AdministratorExistsWithoutPermissionRecords()
    {
        await using var scope = ServiceProvider.CreateAsyncScope();
        var dbContext = scope.ServiceProvider.GetRequiredService<IApplicationDbContext>();
        (await dbContext.Roles.WhereNotDeleted().AnyAsync(x => x.Id == SystemRoles.Administrator.Id, TestContext.Current.CancellationToken)).Should().BeTrue();
        (await dbContext.RolePermissions.WhereNotDeleted().AnyAsync(x => x.RoleId == SystemRoles.Administrator.Id, TestContext.Current.CancellationToken)).Should().BeFalse();
    }

    [Theory]
    [InlineData("duplicate-name", "duplicate-name")]
    [InlineData("duplicate-capitals", "Duplicate-Capitals")]
    public async Task SaveChanges_DuplicateRoleName_UniqueConstraintException(string name1, string name2)
    {
        await using var scope = ServiceProvider.CreateAsyncScope();
        var dbContext = scope.ServiceProvider.GetRequiredService<IApplicationDbContext>();
        dbContext.Roles.AddRange(NewRole(dbContext, name1), NewRole(dbContext, name2));

        await SaveChanges(dbContext).Should().ThrowAsync<UniqueConstraintException>();
    }

    [Fact]
    public async Task SaveChanges_DuplicateRolePermission_UniqueConstraintException()
    {
        await using var scope = ServiceProvider.CreateAsyncScope();
        var dbContext = scope.ServiceProvider.GetRequiredService<IApplicationDbContext>();
        var role = NewRole(dbContext, "duplicate-permission");
        dbContext.Roles.Add(role);
        dbContext.RolePermissions.AddRange(NewRolePermission(dbContext, role.Id), NewRolePermission(dbContext, role.Id));

        await SaveChanges(dbContext).Should().ThrowAsync<UniqueConstraintException>();
    }

    [Fact]
    public async Task SaveChanges_DuplicateUserRole_UniqueConstraintException()
    {
        await using var scope = ServiceProvider.CreateAsyncScope();
        var dbContext = scope.ServiceProvider.GetRequiredService<IApplicationDbContext>();
        var role = NewRole(dbContext, "duplicate-user-role");
        dbContext.Roles.Add(role);
        dbContext.UserRoles.AddRange(NewUserRole(dbContext, role.Id), NewUserRole(dbContext, role.Id));

        await SaveChanges(dbContext).Should().ThrowAsync<UniqueConstraintException>();
    }

    [Fact]
    public async Task SaveChanges_DuplicateUserPermission_UniqueConstraintException()
    {
        await using var scope = ServiceProvider.CreateAsyncScope();
        var dbContext = scope.ServiceProvider.GetRequiredService<IApplicationDbContext>();
        dbContext.UserPermissions.AddRange(NewUserPermission(dbContext, Permissions.Roles.Read), NewUserPermission(dbContext, Permissions.Roles.Read));

        await SaveChanges(dbContext).Should().ThrowAsync<UniqueConstraintException>();
    }

    [Fact]
    public async Task UserPermissions_QueriedWithDifferentCase_NotFound()
    {
        await using var scope = ServiceProvider.CreateAsyncScope();
        var dbContext = scope.ServiceProvider.GetRequiredService<IApplicationDbContext>();
        dbContext.UserPermissions.Add(NewUserPermission(dbContext, Permissions.Users.Read));
        await dbContext.SaveChangesAsync(TestContext.Current.CancellationToken);

        (await dbContext.UserPermissions.WhereNotDeleted().AnyAsync(x => x.UserId == _userId && x.Permission == "users.read", TestContext.Current.CancellationToken)).Should().BeTrue();
        (await dbContext.UserPermissions.WhereNotDeleted().AnyAsync(x => x.UserId == _userId && x.Permission == "Users.Read", TestContext.Current.CancellationToken)).Should().BeFalse();
    }

    [Fact]
    public async Task SaveChanges_SoftDeletedAndAddedAgain_OnlyNewRecordsNotDeletedAndHistoryKept()
    {
        // arrange
        await using var scope = ServiceProvider.CreateAsyncScope();
        var dbContext = scope.ServiceProvider.GetRequiredService<IApplicationDbContext>();
        const string roleName = "added-again";
        var oldRole = NewRole(dbContext, roleName);
        var newRole = NewRole(dbContext, roleName); // same name
        var role = NewRole(dbContext, "added-again-links");
        var (oldRolePermission, newRolePermission) = (NewRolePermission(dbContext, role.Id), NewRolePermission(dbContext, role.Id));
        var (oldUserRole, newUserRole) = (NewUserRole(dbContext, role.Id), NewUserRole(dbContext, role.Id));
        var (oldUserPermission, newUserPermission) = (NewUserPermission(dbContext, Permissions.Countries.Read), NewUserPermission(dbContext, Permissions.Countries.Read));
        dbContext.Roles.AddRange(role, oldRole);
        dbContext.RolePermissions.Add(oldRolePermission);
        dbContext.UserRoles.Add(oldUserRole);
        dbContext.UserPermissions.Add(oldUserPermission);
        await dbContext.SaveChangesAsync(TestContext.Current.CancellationToken);

        // act
        dbContext.Roles.Remove(oldRole); // soft deleted by the AuditingInterceptor
        dbContext.RolePermissions.Remove(oldRolePermission);
        role.Version = Guid.NewGuid(); // covers its permissions, so it has to change with them
        dbContext.UserRoles.Remove(oldUserRole);
        dbContext.UserPermissions.Remove(oldUserPermission);
        await dbContext.SaveChangesAsync(TestContext.Current.CancellationToken);
        dbContext.Roles.Add(newRole);
        dbContext.RolePermissions.Add(newRolePermission);
        role.Version = Guid.NewGuid();
        dbContext.UserRoles.Add(newUserRole);
        dbContext.UserPermissions.Add(newUserPermission);
        await dbContext.SaveChangesAsync(TestContext.Current.CancellationToken);

        // assert
        await AssertIds(dbContext.Roles.Where(x => x.Name == roleName), oldRole.Id, newRole.Id);
        await AssertIds(dbContext.RolePermissions.Where(x => x.RoleId == role.Id), oldRolePermission.Id, newRolePermission.Id);
        await AssertIds(dbContext.UserRoles.Where(x => x.RoleId == role.Id), oldUserRole.Id, newUserRole.Id);
        await AssertIds(dbContext.UserPermissions.Where(x => x.UserId == _userId && x.Permission == Permissions.Countries.Read), oldUserPermission.Id, newUserPermission.Id);

        static async Task AssertIds<T>(IQueryable<T> query, Guid deletedId, Guid currentId) where T : SoftDeletableEntity
        {
            (await query.WhereNotDeleted().Select(x => x.Id).ToListAsync(TestContext.Current.CancellationToken)).Should().Equal(currentId);
            (await query.IncludingDeletedUnchecked().Select(x => x.Id).ToListAsync(TestContext.Current.CancellationToken)).Should().BeEquivalentTo([deletedId, currentId]);
        }
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task SaveChanges_RoleRemovedTogetherWithTrackedPermission_BothSoftDeletedAndStillLinked(bool roleFirst)
    {
        // arrange
        await using var scope = ServiceProvider.CreateAsyncScope();
        var dbContext = scope.ServiceProvider.GetRequiredService<IApplicationDbContext>();
        var role = NewRole(dbContext, $"removed-together-{roleFirst}");
        var rolePermission = NewRolePermission(dbContext, role.Id);
        dbContext.Roles.Add(role);
        dbContext.RolePermissions.Add(rolePermission);
        await dbContext.SaveChangesAsync(TestContext.Current.CancellationToken);

        // act
        if (roleFirst) dbContext.Roles.Remove(role);
        dbContext.RolePermissions.Remove(rolePermission);
        if (!roleFirst) dbContext.Roles.Remove(role);
        await dbContext.SaveChangesAsync(TestContext.Current.CancellationToken);

        // assert
        (await dbContext.Roles.IncludingDeletedUnchecked().SingleAsync(x => x.Id == role.Id, TestContext.Current.CancellationToken)).IsDeleted.Should().BeTrue();
        var storedPermission = await dbContext.RolePermissions.IncludingDeletedUnchecked().SingleAsync(x => x.Id == rolePermission.Id, TestContext.Current.CancellationToken);
        storedPermission.IsDeleted.Should().BeTrue();
        storedPermission.RoleId.Should().Be(role.Id);
    }

    [Fact]
    public async Task SaveChanges_RoleRemovedWhilePermissionTracked_RoleSoftDeletedAndPermissionUnchanged()
    {
        // arrange
        await using var scope = ServiceProvider.CreateAsyncScope();
        var dbContext = scope.ServiceProvider.GetRequiredService<IApplicationDbContext>();
        var role = NewRole(dbContext, "removed-alone");
        var rolePermission = NewRolePermission(dbContext, role.Id);
        dbContext.Roles.Add(role);
        dbContext.RolePermissions.Add(rolePermission);
        await dbContext.SaveChangesAsync(TestContext.Current.CancellationToken);

        // act
        dbContext.Roles.Remove(role);
        await dbContext.SaveChangesAsync(TestContext.Current.CancellationToken);

        // assert
        (await dbContext.Roles.WhereNotDeleted().AnyAsync(x => x.Id == role.Id, TestContext.Current.CancellationToken)).Should().BeFalse();
        (await dbContext.RolePermissions.WhereNotDeleted().SingleAsync(x => x.Id == rolePermission.Id, TestContext.Current.CancellationToken)).RoleId.Should().Be(role.Id);
    }

    private static Func<Task> SaveChanges(IApplicationDbContext dbContext) => () => dbContext.SaveChangesAsync(TestContext.Current.CancellationToken);

    // the audit values are filled in by the AuditingInterceptor when saving
    private static Role NewRole(IApplicationDbContext dbContext, string name) => new() { Id = dbContext.CreateSequentialGuid(), Name = name };
    private static RolePermission NewRolePermission(IApplicationDbContext dbContext, Guid roleId) => new() { Id = dbContext.CreateSequentialGuid(), Permission = Permissions.Users.Read, RoleId = roleId };
    private static UserPermission NewUserPermission(IApplicationDbContext dbContext, string permission) => new() { Id = dbContext.CreateSequentialGuid(), Permission = permission, UserId = _userId };
    private static UserRole NewUserRole(IApplicationDbContext dbContext, Guid roleId) => new() { Id = dbContext.CreateSequentialGuid(), RoleId = roleId, UserId = _userId };
}
