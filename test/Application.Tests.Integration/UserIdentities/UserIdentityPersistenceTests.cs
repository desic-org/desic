using AwesomeAssertions;
using Desic.Application.Common.Interfaces;
using Desic.Domain.UserIdentities;
using Desic.Infrastructure.Data.TestData.Users;
using Desic.Testing.Integration.Db;
using EntityFramework.Exceptions.Common;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace Desic.Application.Tests.Integration.UserIdentities;

public class UserIdentityPersistenceTests(SeededAppDatabase testDatabase) : TestHostDependencyTests(testDatabase), IClassFixture<SeededAppDatabase>
{
    private const string Issuer = "https://issuer.test/";

    [Fact]
    public async Task SaveChanges_SubjectsDifferOnlyByCase_BothSavedAndQueriesMatchExactCase()
    {
        // arrange
        const string subject = "case-Subject";
        await using var scope = ServiceProvider.CreateAsyncScope();
        var dbContext = scope.ServiceProvider.GetRequiredService<IApplicationDbContext>();
        var identity1 = NewItem(dbContext, Issuer, subject, TestUsers.User01Active.Id);
        var identity2 = NewItem(dbContext, Issuer, subject.ToUpperInvariant(), TestUsers.User01Active.Id);
        dbContext.UserIdentities.AddRange(identity1, identity2);

        // act
        await dbContext.SaveChangesAsync(TestContext.Current.CancellationToken);
        var ids = await dbContext.UserIdentities.Where(x => x.Issuer == Issuer && x.Subject == subject).Select(x => x.Id).ToListAsync(TestContext.Current.CancellationToken);

        // assert
        ids.Should().BeEquivalentTo([identity1.Id]);
    }

    [Fact]
    public async Task SaveChanges_ProfileHashOfMaximumLength_SavedAndRead()
    {
        // arrange
        var hash = new string('h', UserIdentity.MaxLengthProfileHash);
        var issuedOn = new DateTime(2026, 5, 6, 7, 8, 9, DateTimeKind.Utc);
        await using var scope = ServiceProvider.CreateAsyncScope();
        var dbContext = scope.ServiceProvider.GetRequiredService<IApplicationDbContext>();
        var identity = NewItem(dbContext, Issuer, "profile-hash-subject", TestUsers.User01Active.Id);
        identity.ProfileHash = hash;
        identity.ProfileTokenIssuedOn = issuedOn;
        dbContext.UserIdentities.Add(identity);

        // act
        await dbContext.SaveChangesAsync(TestContext.Current.CancellationToken);
        dbContext.ClearChangeTracker();
        var saved = await dbContext.UserIdentities.SingleAsync(x => x.Id == identity.Id, TestContext.Current.CancellationToken);

        // assert
        saved.ProfileHash.Should().Be(hash);
        saved.ProfileTokenIssuedOn.Should().Be(issuedOn);
    }

    [Fact]
    public async Task SaveChanges_SameSubjectFromDifferentIssuers_BothSaved()
    {
        // arrange
        const string subject = "shared-subject";
        await using var scope = ServiceProvider.CreateAsyncScope();
        var dbContext = scope.ServiceProvider.GetRequiredService<IApplicationDbContext>();
        dbContext.UserIdentities.AddRange(
            NewItem(dbContext, Issuer, subject, TestUsers.User01Active.Id),
            NewItem(dbContext, "https://other-issuer.test/", subject, TestUsers.User01Active.Id));

        // act
        await dbContext.SaveChangesAsync(TestContext.Current.CancellationToken);

        // assert
        (await dbContext.UserIdentities.CountAsync(x => x.Subject == subject, TestContext.Current.CancellationToken)).Should().Be(2);
    }

    [Fact]
    public async Task SaveChanges_DuplicateIssuerAndSubject_UniqueConstraintException()
    {
        // arrange
        const string subject = "duplicate-subject";
        await using var scope = ServiceProvider.CreateAsyncScope();
        var dbContext = scope.ServiceProvider.GetRequiredService<IApplicationDbContext>();
        dbContext.UserIdentities.AddRange(
            NewItem(dbContext, Issuer, subject, TestUsers.User01Active.Id),
            NewItem(dbContext, Issuer, subject, TestUsers.User03DeletedInactive.Id)); // a different user

        // act
        var act = () => dbContext.SaveChangesAsync(TestContext.Current.CancellationToken);

        // assert
        await act.Should().ThrowAsync<UniqueConstraintException>();
    }

    [Fact]
    public async Task SaveChanges_UserDoesNotExist_ReferenceConstraintException()
    {
        // arrange
        await using var scope = ServiceProvider.CreateAsyncScope();
        var dbContext = scope.ServiceProvider.GetRequiredService<IApplicationDbContext>();
        dbContext.UserIdentities.Add(NewItem(dbContext, Issuer, "no-user-subject", dbContext.CreateSequentialGuid()));

        // act
        var act = () => dbContext.SaveChangesAsync(TestContext.Current.CancellationToken);

        // assert
        await act.Should().ThrowAsync<ReferenceConstraintException>();
    }

    // the audit values are filled in by the AuditingInterceptor when saving
    private static UserIdentity NewItem(IApplicationDbContext dbContext, string issuer, string subject, Guid userId)
        => new() { Id = dbContext.CreateSequentialGuid(), Issuer = issuer, Subject = subject, UserId = userId };
}
