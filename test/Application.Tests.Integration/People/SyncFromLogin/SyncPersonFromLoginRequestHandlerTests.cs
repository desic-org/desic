using AwesomeAssertions;
using Desic.Application.Common;
using Desic.Application.Common.Infrastructure;
using Desic.Application.Common.Interfaces;
using Desic.Application.People.IdentityProvider;
using Desic.Application.People.SyncFromLogin;
using Desic.Application.Users;
using Desic.Application.Users.Current;
using Desic.Application.Users.Get;
using Desic.Application.Users.Register;
using Desic.Application.Users.Update;
using Desic.Domain.Authorization;
using Desic.Domain.People;
using Desic.Infrastructure.Data.TestData.Users;
using Desic.Testing.Integration.Db;
using DispatchR;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Testing;
using System.Reflection;

namespace Desic.Application.Tests.Integration.People.SyncFromLogin;

public class SyncPersonFromLoginRequestHandlerTests(SeededAppDatabase testDatabase) : TestHostDependencyTests(testDatabase), IClassFixture<SeededAppDatabase>
{
    private const string Issuer = "https://issuer.test/";
    private static readonly DateTime Registered = new(2026, 12, 1, 10, 0, 0, DateTimeKind.Utc);

    [Fact]
    public async Task Send_NewerProfile_PersonUpdatedProviderEmailReplacedAndIdentityValuesStored()
    {
        // arrange
        var (user, profile) = await Register("sync-newer", Registered, "Old Name", "old@example.com");
        var newer = Profile(Registered.AddSeconds(10), "New Name", "new@example.com");
        var versionBefore = (await GetPerson(user.PersonId)).Version;

        // act
        var result = await Sync(user, newer);

        // assert
        result.IsSuccess.Should().BeTrue();
        var person = await GetPerson(user.PersonId);
        person.DisplayName.Should().Be("New Name");
        person.Version.Should().NotBe(versionBefore);
        await using var scope = ServiceProvider.CreateAsyncScope();
        var dbContext = scope.ServiceProvider.GetRequiredService<IApplicationDbContext>();
        var emails = await dbContext.EmailAddresses.IncludingDeletedUnchecked().Where(x => x.PersonId == user.PersonId).ToListAsync(TestContext.Current.CancellationToken);
        emails.Should().HaveCount(2);
        emails.Single(x => x.DeletedOn == null).Address.Should().Be("new@example.com");
        emails.Single(x => x.DeletedOn != null).Address.Should().Be("old@example.com"); // soft deleted, so the record doubles as history
        var identity = await dbContext.UserIdentities.SingleAsync(x => x.Subject == "sync-newer", TestContext.Current.CancellationToken);
        identity.ProfileHash.Should().Be(newer.Hash).And.NotBe(profile.Hash);
        identity.ProfileTokenIssuedOn.Should().Be(Registered.AddSeconds(10));
    }

    [Fact]
    public async Task Send_ContactDetailsChangedAndBackAgain_FirstOnesAddedAgain()
    {
        // arrange
        var (user, _) = await Register("sync-back", Registered, "Name", null);
        (await Sync(user, WithContactDetails(10, "first@example.com", "+31612345678"))).IsSuccess.Should().BeTrue();
        (await Sync(user, WithContactDetails(20, "second@example.com", "+31687654321"))).IsSuccess.Should().BeTrue();

        // act
        var result = await Sync(user, WithContactDetails(30, "first@example.com", "+31612345678"));

        // assert
        result.IsSuccess.Should().BeTrue();
        (await GetEmailAddresses(user.PersonId)).Should().ContainSingle().Which.Address.Should().Be("first@example.com");
        await using var scope = ServiceProvider.CreateAsyncScope();
        var phoneNumbers = await scope.ServiceProvider.GetRequiredService<IApplicationDbContext>().PhoneNumbers.WhereNotDeleted().Where(x => x.PersonId == user.PersonId).ToListAsync(TestContext.Current.CancellationToken);
        phoneNumbers.Should().ContainSingle().Which.Number.Should().Be("+31612345678");

        static IdentityProviderProfile WithContactDetails(int seconds, string emailAddress, string phoneNumber)
            => IdentityProviderProfile.Create("Name", null, null, null, null, emailAddress, false, phoneNumber, false, Registered.AddSeconds(seconds));
    }

    [Fact]
    public async Task Send_TokenWithTimeZoneAfterRegisteringWithTheOnesOfTheBrowser_OnlyTheTimeZoneReplaced()
    {
        // arrange
        const string subject = "sync-browser";
        var model = new RegisterUser { Username = subject, Locale = "nl-NL", TimeZone = "Asia/Calcutta" };
        (await Run(x => x.Send(new RegisterUserRequest { Identity = new ExternalIdentity(Issuer, subject), Model = model, Profile = Profile(Registered, "Name", null) }, TestContext.Current.CancellationToken))).IsSuccess.Should().BeTrue();
        var user = await GetCurrentUser(subject);
        var before = await GetPerson(user.PersonId);

        // act
        var result = await Sync(user, IdentityProviderProfile.Create("Name", null, null, null, "Europe/London", null, false, null, false, Registered.AddSeconds(10)));

        // assert
        result.IsSuccess.Should().BeTrue();
        (before.TimeZone, before.TimeZoneSource).Should().Be(("Asia/Calcutta", ValueSource.User));
        var person = await GetPerson(user.PersonId);
        (person.TimeZone, person.TimeZoneSource).Should().Be(("Europe/London", ValueSource.IdentityProvider));
        (person.Locale, person.LocaleSource).Should().Be(("nl-NL", ValueSource.User));
    }

    [Fact]
    public async Task Send_SameProfileAgain_NothingWritten()
    {
        // arrange
        var (user, _) = await Register("sync-again", Registered, "Old Name", null);
        var newer = Profile(Registered.AddSeconds(10), "New Name", null);
        (await Sync(user, newer)).IsSuccess.Should().BeTrue();
        var person = await GetPerson(user.PersonId);
        var current = await GetCurrentUser("sync-again");

        // act
        var result = await Sync(current, newer);

        // assert
        result.IsSuccess.Should().BeTrue();
        var after = await GetPerson(user.PersonId);
        after.Version.Should().Be(person.Version);
        after.ModifiedOn.Should().Be(person.ModifiedOn);
    }

    [Fact]
    public async Task Send_TwoSyncsInParallel_BothSucceedAndTheValuesAreAppliedOnce()
    {
        // arrange
        var (user, _) = await Register("sync-parallel", Registered, "Old Name", "old@example.com");
        var newer = Profile(Registered.AddSeconds(10), "New Name", "new@example.com");
        using var barrier = new Barrier(2);
        var logger = new FakeLogger<SyncPersonFromLoginRequestHandler>();

        // act: both load the person before either saves
        var results = await Task.WhenAll(Enumerable.Range(0, 2).Select(_ => Task.Run(async () =>
        {
            await using var scope = ServiceProvider.CreateAsyncScope();
            var dbContext = BeforeSave(scope.ServiceProvider.GetRequiredService<IApplicationDbContext>(), () => { barrier.SignalAndWait(TimeSpan.FromSeconds(30)).Should().BeTrue(); return Task.CompletedTask; });
            return await new SyncPersonFromLoginRequestHandler(logger, dbContext)
                .Handle(new SyncPersonFromLoginRequest { CurrentUser = user, Profile = newer }, TestContext.Current.CancellationToken);
        }, TestContext.Current.CancellationToken)));

        // assert
        results.Should().OnlyContain(x => x.IsSuccess);
        logger.Collector.GetSnapshot().Should().ContainSingle(x => x.Message.Contains("concurrently", StringComparison.Ordinal)); // one of them lost the race, so they did run at the same time
        (await GetPerson(user.PersonId)).DisplayName.Should().Be("New Name");
        await using var scope = ServiceProvider.CreateAsyncScope();
        var dbContext = scope.ServiceProvider.GetRequiredService<IApplicationDbContext>();
        var emails = await dbContext.EmailAddresses.IncludingDeletedUnchecked().Where(x => x.PersonId == user.PersonId).ToListAsync(TestContext.Current.CancellationToken);
        emails.Where(x => x.DeletedOn == null).Should().ContainSingle().Which.Address.Should().Be("new@example.com");
        emails.Should().HaveCount(2); // the old one, soft deleted, and one new one: no duplicate
    }

    [Fact]
    public async Task Send_LostTheRaceThenUpdateUserOnTheSameDbContext_OnlyTheUpdateSavedAndTheWinnersValuesKept()
    {
        // arrange
        var (user, _) = await Register("sync-died", Registered, "Old Name", "old@example.com");
        var winner = Profile(Registered.AddSeconds(10), "Winner Name", "winner@example.com");
        var loser = Profile(Registered.AddSeconds(5), "Loser Name", "loser@example.com");
        await using var scope = ServiceProvider.CreateAsyncScope();
        var dbContext = scope.ServiceProvider.GetRequiredService<IApplicationDbContext>();
        var racing = BeforeSave(dbContext, async () => (await Sync(user, winner)).IsSuccess.Should().BeTrue()); // the winner saves after the loser loaded and before it saves

        // act
        var lost = await new SyncPersonFromLoginRequestHandler(new FakeLogger<SyncPersonFromLoginRequestHandler>(), racing)
            .Handle(new SyncPersonFromLoginRequest { CurrentUser = user, Profile = loser }, TestContext.Current.CancellationToken);
        var stored = await Run(x => x.Send(new GetUserByIdRequest { CurrentUser = TestCallers.Nobody, Id = user.Id }, TestContext.Current.CancellationToken));
        var updated = await scope.ServiceProvider.GetRequiredService<IMediator>()
            .Send(new UpdateUserRequest { CurrentUser = Administrator(), Id = user.Id, Model = new UpdateUser { Username = "sync-died-new" }, Version = stored.Value.Version }, TestContext.Current.CancellationToken);

        // assert
        lost.IsSuccess.Should().BeTrue();
        updated.IsSuccess.Should().BeTrue(); // the loser's person and rows were not saved with it (the interceptor would throw for a row without its person)
        (await GetPerson(user.PersonId)).DisplayName.Should().Be("Winner Name");
        await using var check = ServiceProvider.CreateAsyncScope();
        var emails = await check.ServiceProvider.GetRequiredService<IApplicationDbContext>().EmailAddresses.IncludingDeletedUnchecked().Where(x => x.PersonId == user.PersonId).ToListAsync(TestContext.Current.CancellationToken);
        emails.Select(x => x.Address).Should().BeEquivalentTo("old@example.com", "winner@example.com");
    }

    [Fact]
    public async Task Send_PersonSoftDeleted_SuccessAndNothingChanged()
    {
        // arrange
        var (user, profile) = await Register("sync-person-deleted", Registered, "Old Name", null);
        await using (var scope = ServiceProvider.CreateAsyncScope())
        {
            var dbContext = scope.ServiceProvider.GetRequiredService<IApplicationDbContext>();
            var person = await dbContext.People.WhereNotDeleted().AsTracking().SingleAsync(x => x.Id == user.PersonId, TestContext.Current.CancellationToken);
            dbContext.People.Remove(person); // a soft delete
            await dbContext.SaveChangesAsync(TestContext.Current.CancellationToken);
        }

        // act
        var result = await Sync(user, Profile(Registered.AddSeconds(10), "New Name", null));

        // assert
        result.IsSuccess.Should().BeTrue();
        await using var check = ServiceProvider.CreateAsyncScope();
        var db = check.ServiceProvider.GetRequiredService<IApplicationDbContext>();
        (await db.People.IncludingDeletedUnchecked().SingleAsync(x => x.Id == user.PersonId, TestContext.Current.CancellationToken)).DisplayName.Should().Be("Old Name");
        (await db.UserIdentities.SingleAsync(x => x.Subject == "sync-person-deleted", TestContext.Current.CancellationToken)).ProfileHash.Should().Be(profile.Hash);
    }

    [Theory]
    [InlineData("get_People")] // the winner commits before the older token's sync has read anything
    [InlineData("get_UserIdentities")] // ... after it read the person and before it reads the identity
    public async Task Send_NewerSyncCommitsBetweenTheReads_OlderTokensValuesDoNotWin(string getter)
    {
        // arrange
        var subject = $"sync-between-{getter}";
        var (user, _) = await Register(subject, Registered, "Old Name", "old@example.com");
        var winner = Profile(Registered.AddSeconds(10), "Winner Name", "winner@example.com");
        var loser = Profile(Registered.AddSeconds(5), "Loser Name", "loser@example.com");
        await using var scope = ServiceProvider.CreateAsyncScope();
        var racing = BeforeFirstRead(scope.ServiceProvider.GetRequiredService<IApplicationDbContext>(), getter, async () => (await Sync(user, winner)).IsSuccess.Should().BeTrue());

        // act
        var result = await new SyncPersonFromLoginRequestHandler(new FakeLogger<SyncPersonFromLoginRequestHandler>(), racing)
            .Handle(new SyncPersonFromLoginRequest { CurrentUser = user, Profile = loser }, TestContext.Current.CancellationToken);

        // assert
        result.IsSuccess.Should().BeTrue();
        (await GetPerson(user.PersonId)).DisplayName.Should().Be("Winner Name");
        await using var check = ServiceProvider.CreateAsyncScope();
        var db = check.ServiceProvider.GetRequiredService<IApplicationDbContext>();
        var identity = await db.UserIdentities.SingleAsync(x => x.Subject == subject, TestContext.Current.CancellationToken);
        identity.ProfileHash.Should().Be(winner.Hash);
        identity.ProfileTokenIssuedOn.Should().Be(Registered.AddSeconds(10));
        (await db.EmailAddresses.WhereNotDeleted().Where(x => x.PersonId == user.PersonId).Select(x => x.Address).ToListAsync(TestContext.Current.CancellationToken)).Should().Equal("winner@example.com");
    }

    [Fact]
    public async Task Send_NewerSyncOfTheSamePersonChangesNothingOnThePerson_OlderTokensValuesDoNotWin()
    {
        // arrange: the person already has the values of the newer token, from another login of the same user
        var (user, _) = await Register("sync-nothing-changed", Registered, "Old Name", null);
        await using (var scope = ServiceProvider.CreateAsyncScope())
        {
            var dbContext = scope.ServiceProvider.GetRequiredService<IApplicationDbContext>();
            dbContext.UserIdentities.Add(new Desic.Domain.UserIdentities.UserIdentity { Id = dbContext.CreateSequentialGuid(), Issuer = Issuer, Subject = "sync-nothing-changed-b", UserId = user.Id });
            await dbContext.SaveChangesAsync(TestContext.Current.CancellationToken);
        }

        var winner = Profile(Registered.AddSeconds(20), "Winner Name", null);
        (await Sync(await GetCurrentUser("sync-nothing-changed-b"), Profile(Registered.AddSeconds(5), "Winner Name", null))).IsSuccess.Should().BeTrue();
        var older = Profile(Registered.AddSeconds(10), "Loser Name", null);
        await using var racingScope = ServiceProvider.CreateAsyncScope();
        // the winner commits after the older sync read the person and the identity: it has nothing to change on the person, only on the identity
        var racing = BeforeFirstRead(racingScope.ServiceProvider.GetRequiredService<IApplicationDbContext>(), "get_EmailAddresses", async () => (await Sync(user, winner)).IsSuccess.Should().BeTrue());

        // act
        var result = await new SyncPersonFromLoginRequestHandler(new FakeLogger<SyncPersonFromLoginRequestHandler>(), racing)
            .Handle(new SyncPersonFromLoginRequest { CurrentUser = user, Profile = older }, TestContext.Current.CancellationToken);

        // assert
        result.IsSuccess.Should().BeTrue();
        (await GetPerson(user.PersonId)).DisplayName.Should().Be("Winner Name");
        await using var check = ServiceProvider.CreateAsyncScope();
        var identity = await check.ServiceProvider.GetRequiredService<IApplicationDbContext>().UserIdentities.SingleAsync(x => x.Subject == "sync-nothing-changed", TestContext.Current.CancellationToken);
        identity.ProfileHash.Should().Be(winner.Hash);
        identity.ProfileTokenIssuedOn.Should().Be(Registered.AddSeconds(20));
    }

    [Fact]
    public async Task Send_LoginWithoutValuesAndNothingApplied_ValuesOfAnotherLoginKept()
    {
        // arrange
        var (user, _) = await Register("sync-other-login", Registered, "Ann Smith", "ann@example.com");
        await using (var scope = ServiceProvider.CreateAsyncScope())
        {
            var dbContext = scope.ServiceProvider.GetRequiredService<IApplicationDbContext>();
            dbContext.UserIdentities.Add(new Desic.Domain.UserIdentities.UserIdentity { Id = dbContext.CreateSequentialGuid(), Issuer = Issuer, Subject = "sync-other-login-b", UserId = user.Id });
            await dbContext.SaveChangesAsync(TestContext.Current.CancellationToken);
        }

        var second = await GetCurrentUser("sync-other-login-b");
        var version = (await GetPerson(user.PersonId)).Version;

        // act
        var result = await Sync(second, IdentityProviderProfile.Empty);

        // assert
        result.IsSuccess.Should().BeTrue();
        (await GetPerson(user.PersonId)).Version.Should().Be(version);
        (await GetEmailAddresses(user.PersonId)).Should().ContainSingle().Which.Source.Should().Be(ValueSource.IdentityProvider);
    }

    private async Task<List<Desic.Domain.EmailAddresses.EmailAddress>> GetEmailAddresses(Guid personId)
    {
        await using var scope = ServiceProvider.CreateAsyncScope();
        return await scope.ServiceProvider.GetRequiredService<IApplicationDbContext>().EmailAddresses.WhereNotDeleted().Where(x => x.PersonId == personId).ToListAsync(TestContext.Current.CancellationToken);
    }

    private static IdentityProviderProfile Profile(DateTime? issuedOn, string name, string? email)
        => IdentityProviderProfile.Create(name, null, null, null, null, email, false, null, false, issuedOn);

    private static CurrentUser Administrator() => new(Id: TestUsers.User01Active.Id, Username: TestUsers.User01Active.Username, Permissions: Permissions.All) { IsAdministrator = true };

    private async Task<(CurrentUser User, IdentityProviderProfile Profile)> Register(string subject, DateTime issuedOn, string name, string? email)
    {
        var profile = Profile(issuedOn, name, email);
        var registered = await Run(x => x.Send(new RegisterUserRequest { Identity = new ExternalIdentity(Issuer, subject), Model = new RegisterUser { Username = subject }, Profile = profile }, TestContext.Current.CancellationToken));
        registered.IsSuccess.Should().BeTrue();
        return (await GetCurrentUser(subject), profile);
    }

    private async Task<CurrentUser> GetCurrentUser(string subject)
    {
        var result = await Run(x => x.Send(new GetCurrentUserRequest { Identity = new ExternalIdentity(Issuer, subject) }, TestContext.Current.CancellationToken));
        result.IsSuccess.Should().BeTrue();
        return result.Value;
    }

    private Task<Result<Success>> Sync(CurrentUser user, IdentityProviderProfile profile)
        => Run(x => x.Send(new SyncPersonFromLoginRequest { CurrentUser = user, Profile = profile }, TestContext.Current.CancellationToken));

    private async Task<Person> GetPerson(Guid id)
    {
        await using var scope = ServiceProvider.CreateAsyncScope();
        return await scope.ServiceProvider.GetRequiredService<IApplicationDbContext>().People.WhereNotDeleted().SingleAsync(x => x.Id == id, TestContext.Current.CancellationToken);
    }

    // each request gets its own scope, as in the Api
    private async Task<T> Run<T>(Func<IMediator, Task<T>> send)
    {
        await using var scope = ServiceProvider.CreateAsyncScope();
        return await send(scope.ServiceProvider.GetRequiredService<IMediator>());
    }

    // the real context, except that saving first waits for a callback: lets a test decide who saves first
    private static IApplicationDbContext BeforeSave(IApplicationDbContext inner, Func<Task> beforeSave) => WithHook(inner, nameof(IApplicationDbContext.SaveChangesAsync), beforeSave, once: false);

    // the real context, except that the first read of a table (its getter, e.g. get_People) first runs the callback: lets a test commit another sync between two reads of the handler
    private static IApplicationDbContext BeforeFirstRead(IApplicationDbContext inner, string getter, Func<Task> callback) => WithHook(inner, getter, callback, once: true);

    private static IApplicationDbContext WithHook(IApplicationDbContext inner, string method, Func<Task> callback, bool once)
    {
        var proxy = DispatchProxy.Create<IApplicationDbContext, HookInterceptor>();
        var interceptor = (HookInterceptor)(object)proxy;
        interceptor.Inner = inner;
        interceptor.Method = method;
        interceptor.Callback = callback;
        interceptor.Once = once;
        return proxy;
    }

    public class HookInterceptor : DispatchProxy
    {
        public IApplicationDbContext Inner { get; set; } = null!;
        public string Method { get; set; } = null!;
        public Func<Task> Callback { get; set; } = null!;
        public bool Once { get; set; }
        private int _calls;

        protected override object? Invoke(MethodInfo? targetMethod, object?[]? args)
        {
            ArgumentNullException.ThrowIfNull(targetMethod);
            if (targetMethod.Name != Method) return targetMethod.Invoke(Inner, args);
            if (Method == nameof(IApplicationDbContext.SaveChangesAsync)) return SaveAsync((CancellationToken)args![0]!);
            if (Interlocked.Increment(ref _calls) == 1 || !Once) Callback().GetAwaiter().GetResult();
            return targetMethod.Invoke(Inner, args);
        }

        private async Task<int> SaveAsync(CancellationToken cancellationToken)
        {
            await Callback();
            return await Inner.SaveChangesAsync(cancellationToken);
        }
    }
}
