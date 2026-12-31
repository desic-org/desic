using AwesomeAssertions;
using Desic.Application.Common.Infrastructure;
using Desic.Application.SystemStatuses;
using Desic.Domain.Roles;
using Desic.Domain.SystemStatuses;
using Desic.Domain.UserListPreferences;
using Desic.Infrastructure.Data;
using Desic.Infrastructure.Data.Providers;
using Desic.Infrastructure.Data.TestData.Users;
using Desic.Testing.Integration.Db;
using Desic.Testing.Integration.Hosting;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Storage;
using Microsoft.Extensions.DependencyInjection;
using System.Data;
using System.Data.Common;
using System.Transactions;

namespace Desic.Application.Tests.Integration.SystemStatuses;

// refusing to save what the mode of the system doesn't allow (SystemModeInterceptor of Infrastructure)
public class SystemModeTests(SeededAppDatabase testDatabase) : TestHostDependencyTests(testDatabase), IClassFixture<SeededAppDatabase>
{
    private const string Message = "Back at 14:00";
    private const SystemMode UnknownMode = (SystemMode)3;
    private static readonly TimeSpan _busyTime = TimeSpan.FromSeconds(1);
    private readonly SeededAppDatabase _testDatabase = testDatabase;

    public static TheoryData<SystemMode?, bool, bool, bool, bool> Saves()
    {
        var result = new TheoryData<SystemMode?, bool, bool, bool, bool>();
        SystemMode?[] modes = [null, SystemMode.Normal, SystemMode.ReadOnly, SystemMode.Down, UnknownMode, (SystemMode)(-1)];
        bool[] options = [false, true];
        foreach (var mode in modes)
        {
            foreach (var ownTransaction in options)
            {
                foreach (var useAsync in options)
                {
                    result.Add(mode, /*role*/ true, /*preference*/ false, ownTransaction, useAsync);
                    result.Add(mode, false, true, ownTransaction, useAsync);
                    result.Add(mode, true, true, ownTransaction, useAsync);
                }
            }
        }
        return result;
    }

    [Theory]
    [MemberData(nameof(Saves))]
    public async Task SaveChanges_EveryMode_OnlySavedWhenTheModeAllowsEverythingInIt(SystemMode? mode, bool role, bool preference, bool ownTransaction, bool useAsync)
    {
        // arrange
        await SetMode(mode); // null: there is no record
        await using var scope = ServiceProvider.CreateAsyncScope();
        var context = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        var newRole = NewRole(context);
        var newPreference = NewPreference(context);
        if (role) context.Roles.Add(newRole);
        if (preference) context.UserListPreferences.Add(newPreference);

        // act
        Func<Task> act = async () =>
        {
            await using var transaction = ownTransaction ? await context.Database.BeginTransactionAsync(TestContext.Current.CancellationToken) : null;
            await Save(context, useAsync);
            if (transaction != null) await transaction.CommitAsync(TestContext.Current.CancellationToken);
        };

        // assert
        var allowed = mode is null or SystemMode.Normal || (mode == SystemMode.ReadOnly && !role);
        if (allowed)
        {
            await act.Should().NotThrowAsync();
        }
        else
        {
            var exception = (await act.Should().ThrowAsync<SystemModeException>()).Which;
            exception.Mode.Should().Be(mode == SystemMode.ReadOnly ? SystemMode.ReadOnly : SystemMode.Down);
            exception.UserMessage.Should().Be(Message);
        }
        AssertNoTransactionLeft(context);
        (await Exists<Role>(newRole.Id)).Should().Be(allowed && role);
        (await Exists<UserListPreference>(newPreference.Id)).Should().Be(allowed && preference);
    }

    [Theory]
    [InlineData(EntityState.Modified)]
    [InlineData(EntityState.Deleted)]
    public async Task SaveChanges_ExistingRecords_NotChanged(EntityState state)
    {
        // arrange
        await SetMode(SystemMode.Normal);
        await using var scope = ServiceProvider.CreateAsyncScope();
        var context = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        var role = NewRole(context);
        var name = role.Name;
        var preference = NewPreference(context);
        context.Roles.Add(role);
        context.UserListPreferences.Add(preference);
        await Save(context);

        // act and assert
        await SetMode(SystemMode.Down);
        if (state == EntityState.Modified) preference.PageSize = 25;
        else context.UserListPreferences.Remove(preference); // really deleted
        await FluentActions.Awaiting(() => Save(context)).Should().ThrowAsync<SystemModeException>();
        (await GetContext(x => x.UserListPreferences.SingleAsync(p => p.Id == preference.Id, TestContext.Current.CancellationToken))).PageSize.Should().BeNull();

        await SetMode(SystemMode.ReadOnly);
        if (state == EntityState.Modified) role.Name += " changed";
        else context.Roles.Remove(role); // becomes a soft delete
        await FluentActions.Awaiting(() => Save(context)).Should().ThrowAsync<SystemModeException>();
        (await GetContext(x => x.Roles.WhereNotDeleted().SingleAsync(r => r.Id == role.Id, TestContext.Current.CancellationToken))).Name.Should().Be(name); // also not deleted
    }

    [Theory]
    [InlineData(SystemMode.Normal)]
    [InlineData(SystemMode.ReadOnly)]
    [InlineData(SystemMode.Down)]
    [InlineData(UnknownMode)]
    public async Task SaveChanges_OnlyTheModeOrNothing_SavedInEveryMode(SystemMode mode)
    {
        // arrange
        await SetMode(mode);
        await using var scope = ServiceProvider.CreateAsyncScope();
        var context = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();

        foreach (var newMode in Enum.GetValues<SystemMode>())
        {
            // act
            await Save(context); // without changes
            var status = await context.SystemStatuses.AsTracking().SingleAsync(TestContext.Current.CancellationToken);
            status.Mode = newMode;
            await Save(context);
            context.ClearChangeTracker();

            // assert
            (await GetMode()).Should().Be(newMode);
            await SetMode(mode);
        }
    }

    [Fact]
    public async Task SaveChanges_ModeTogetherWithSomethingElse_RefusedAndModeUnchanged() // otherwise anything could be saved by also saving the mode
    {
        // arrange
        await SetMode(SystemMode.Down);
        await using var scope = ServiceProvider.CreateAsyncScope();
        var context = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        (await context.SystemStatuses.AsTracking().SingleAsync(TestContext.Current.CancellationToken)).Mode = SystemMode.Normal;
        context.Roles.Add(NewRole(context));

        // act
        var act = () => Save(context);

        // assert
        await act.Should().ThrowAsync<SystemModeException>();
        (await GetMode()).Should().Be(SystemMode.Down);
    }

    // the request already knows the mode in the first case, so EF Core has to do nothing (and logs no error); in the second it only finds out in the transaction
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task SaveChanges_AfterARefusal_SameContextCanSaveAgain(bool statusKnown)
    {
        // arrange
        await SetMode(SystemMode.ReadOnly);
        await using var scope = ServiceProvider.CreateAsyncScope();
        var context = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        var accessor = scope.ServiceProvider.GetRequiredService<SystemStatusAccessor>();
        if (statusKnown) accessor.Status = new() { Mode = SystemMode.ReadOnly, MinimumMode = SystemMode.Normal, Message = Message };
        var (first, second) = (NewRole(context), NewRole(context));

        // act and assert
        context.Roles.Add(first);
        await FluentActions.Awaiting(() => Save(context)).Should().ThrowAsync<SystemModeException>().Where(x => x.UserMessage == Message);
        AssertNoTransactionLeft(context);

        await using (var transaction = await context.Database.BeginTransactionAsync(TestContext.Current.CancellationToken)) // still read-only, but nothing is saved here
        {
            (await context.Roles.WhereNotDeleted().AnyAsync(x => x.Id == first.Id, TestContext.Current.CancellationToken)).Should().BeFalse();
            await transaction.CommitAsync(TestContext.Current.CancellationToken);
        }

        await SetMode(SystemMode.Normal); // isn't possible with sqlite while a transaction is left
        accessor.Status = null;
        await Save(context);
        await using (var transaction = await context.Database.BeginTransactionAsync(TestContext.Current.CancellationToken))
        {
            context.Roles.Add(second);
            await Save(context);
            await transaction.CommitAsync(TestContext.Current.CancellationToken);
        }
        (await Exists<Role>(first.Id)).Should().BeTrue();
        (await Exists<Role>(second.Id)).Should().BeTrue();
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task SaveChanges_RefusedWithConnectionOfTheUseCase_StaysOpenWithoutTransaction(bool useAsync)
    {
        // arrange
        await SetMode(SystemMode.ReadOnly);
        await using var scope = ServiceProvider.CreateAsyncScope();
        var context = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        await context.Database.OpenConnectionAsync(TestContext.Current.CancellationToken);
        context.Roles.Add(NewRole(context));

        // act
        await FluentActions.Awaiting(() => Save(context, useAsync)).Should().ThrowAsync<SystemModeException>();

        // assert
        context.Database.GetDbConnection().State.Should().Be(ConnectionState.Open);
        await SetMode(SystemMode.Normal); // has to wait for a transaction that is left
        await Save(context, useAsync);
    }

    [Theory]
    [InlineData(null, false)]
    [InlineData(null, true)]
    [InlineData(typeof(TimeoutException), false)]
    [InlineData(typeof(TimeoutException), true)]
    [InlineData(typeof(OperationCanceledException), false)]
    [InlineData(typeof(OperationCanceledException), true)]
    public async Task BeginTransaction_ReadOnlyAfterASaveInTheSameContext_NotChecked(Type? failure, bool useAsync) // what the save needed is forgotten, however it ended
    {
        // arrange
        await SetMode(SystemMode.Normal);
        await using var host = await NewHost(configure: options =>
        {
            if (failure != null) options.AddInterceptors(new FailFirstInsert((Exception)Activator.CreateInstance(failure)!));
        });
        await using var scope = host.ServiceProvider.CreateAsyncScope();
        var context = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        context.Roles.Add(NewRole(context));
        var act = () => Save(context, useAsync);
        if (failure == null) await act.Should().NotThrowAsync();
        else await act.Should().ThrowAsync<Exception>().Where(x => x.GetBaseException().GetType() == failure);
        await SetMode(SystemMode.ReadOnly);

        // act
        await using var transaction = await context.Database.BeginTransactionAsync(TestContext.Current.CancellationToken);

        // assert
        (await context.Roles.WhereNotDeleted().AnyAsync(TestContext.Current.CancellationToken)).Should().BeTrue();
    }

    [Theory]
    [InlineData(SystemMode.ReadOnly, SystemMode.Normal)]
    [InlineData(SystemMode.Normal, SystemMode.ReadOnly)] // changed since the request has read it
    public async Task SaveChanges_StatusOfRequestAndDatabaseDiffer_EachOneCanRefuse(SystemMode ofRequest, SystemMode ofDatabase)
    {
        // arrange
        await SetMode(ofDatabase);
        await using var scope = ServiceProvider.CreateAsyncScope();
        var context = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        scope.ServiceProvider.GetRequiredService<SystemStatusAccessor>().Status = new() { Mode = ofRequest, MinimumMode = SystemMode.Normal };
        context.Roles.Add(NewRole(context));

        // act
        var act = () => Save(context);

        // assert
        (await act.Should().ThrowAsync<SystemModeException>()).Which.Mode.Should().Be(SystemMode.ReadOnly);
    }

    [Theory]
    [InlineData(SystemMode.ReadOnly)]
    [InlineData(SystemMode.Down)]
    public async Task SaveChanges_StricterModeInConfiguration_Refused(SystemMode mode)
    {
        // arrange
        await SetMode(SystemMode.Normal);
        await using var host = await NewHost(commandLineArgs: ["--SystemStatus:Mode", $"{mode}", "--SystemStatus:Message", "of the configuration"]);
        await using var scope = host.ServiceProvider.CreateAsyncScope();
        var context = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        context.UserListPreferences.Add(NewPreference(context));
        if (mode == SystemMode.ReadOnly) await Save(context);
        context.Roles.Add(NewRole(context));

        // act
        var act = () => Save(context);

        // assert
        var exception = (await act.Should().ThrowAsync<SystemModeException>()).Which;
        (exception.Mode, exception.UserMessage).Should().Be((mode, "of the configuration"));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task SaveMode_WhileASaveIsBusy_WaitsForIt(bool recordExists)
    {
        // arrange
        await SetMode(recordExists ? SystemMode.Normal : null);
        await using var scope = ServiceProvider.CreateAsyncScope();
        var context = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        await using var transaction = await context.Database.BeginTransactionAsync(TestContext.Current.CancellationToken);
        var role = NewRole(context);
        context.Roles.Add(role);
        await Save(context);

        // act
        var change = Task.Run(() => SetMode(SystemMode.ReadOnly), TestContext.Current.CancellationToken); // a thread of its own: sqlite waits without releasing it

        // assert
        (await Task.WhenAny(change, Task.Delay(_busyTime, TestContext.Current.CancellationToken))).Should().NotBe(change);
        role.Name += " changed";
        await Save(context); // in the same transaction, so this doesn't wait for the change that is waiting
        await transaction.CommitAsync(TestContext.Current.CancellationToken);
        await change;
        (await GetContext(x => x.Roles.WhereNotDeleted().SingleAsync(r => r.Id == role.Id, TestContext.Current.CancellationToken))).Name.Should().Be(role.Name);
        context.Roles.Add(NewRole(context));
        await FluentActions.Awaiting(() => Save(context)).Should().ThrowAsync<SystemModeException>();
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task SaveChanges_WhileTheModeIsBeingChanged_WaitsAndIsRefused(bool recordExists)
    {
        // arrange
        await SetMode(recordExists ? SystemMode.Normal : null);
        await using var scope = ServiceProvider.CreateAsyncScope();
        var context = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        await using var transaction = await context.Database.BeginTransactionAsync(TestContext.Current.CancellationToken);
        await SetMode(context, SystemMode.ReadOnly);

        // act
        var save = Task.Run(async () =>
        {
            await using var otherScope = ServiceProvider.CreateAsyncScope();
            var otherContext = otherScope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
            otherContext.Roles.Add(NewRole(otherContext));
            await Save(otherContext);
        }, TestContext.Current.CancellationToken);

        // assert
        (await Task.WhenAny(save, Task.Delay(_busyTime, TestContext.Current.CancellationToken))).Should().NotBe(save);
        await transaction.CommitAsync(TestContext.Current.CancellationToken);
        await FluentActions.Awaiting(() => save).Should().ThrowAsync<SystemModeException>();
    }

    [Theory]
    [InlineData(SystemMode.Normal)]
    [InlineData(SystemMode.ReadOnly)]
    public async Task SaveChanges_RepeatedAfterTemporaryError_ModeCheckedAgain(SystemMode modeBeforeRepeating) // as with EnableRetryOnFailure
    {
        // arrange
        await SetMode(SystemMode.Normal);
        var failOnce = new FailFirstInsert(new TimeoutException());
        var repeated = 0;
        await using var host = await NewHost(configure: options =>
        {
            var infrastructure = (IDbContextOptionsBuilderInfrastructure)options;
            infrastructure.AddOrUpdateExtension(RelationalOptionsExtension.Extract(options.Options).WithExecutionStrategyFactory(dependencies => new RepeatOnceStrategy(dependencies, beforeRepeating: () =>
            {
                repeated++;
                SetMode(modeBeforeRepeating).GetAwaiter().GetResult();
            })));
            options.AddInterceptors(failOnce);
        });
        await using var scope = host.ServiceProvider.CreateAsyncScope();
        var context = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        var role = NewRole(context);
        context.Roles.Add(role);

        // act
        var act = () => Save(context);

        // assert
        if (modeBeforeRepeating == SystemMode.Normal) await act.Should().NotThrowAsync();
        else await act.Should().ThrowAsync<SystemModeException>();
        repeated.Should().Be(1);
        (await Exists<Role>(role.Id)).Should().Be(modeBeforeRepeating == SystemMode.Normal);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task SaveChanges_TransactionOfSystemTransactions_Throws(bool transactionScope) // the mode can't be checked in it, not even when it is normal
    {
        // arrange
        await SetMode(SystemMode.Normal);
        await using var scope = ServiceProvider.CreateAsyncScope();
        var context = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        var role = NewRole(context);
        context.Roles.Add(role);
        if (!transactionScope) Assert.SkipUnless(DbProvider == Testing.Integration.DbProvider.SqlServer, "Sqlite can't take part in such a transaction");

        // act
        using (var transaction = transactionScope ? new TransactionScope(TransactionScopeAsyncFlowOption.Enabled) : null)
        using (var enlisted = transactionScope ? null : new CommittableTransaction())
        {
            if (enlisted != null)
            {
                await context.Database.OpenConnectionAsync(TestContext.Current.CancellationToken);
                context.Database.EnlistTransaction(enlisted);
            }
            var act = () => Save(context);
            await act.Should().ThrowAsync<NotSupportedException>().WithMessage("*TransactionScope*");
            transaction?.Complete();
            enlisted?.Commit();
        }

        // assert
        (await Exists<Role>(role.Id)).Should().BeFalse();
    }

    [Fact]
    public async Task SaveChanges_ManyAtTheSameMomentAsTheMode_AllSucceed()
    {
        // arrange
        const int savers = 6;
        const int savesEach = 20;
        await SetMode(SystemMode.Normal);

        // act
        var saveMode = Task.WhenAll(Enumerable.Range(0, savers).Select(_ => Task.Run(async () =>
        {
            for (var i = 0; i < savesEach; i++) await SetMode(SystemMode.Normal, $"{Guid.NewGuid()}");
        }, TestContext.Current.CancellationToken)));
        var ids = await Task.WhenAll(Enumerable.Range(0, savers).Select(_ => Task.Run(async () =>
        {
            await using var scope = ServiceProvider.CreateAsyncScope();
            var context = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
            var role = NewRole(context);
            context.Roles.Add(role);
            await Save(context);
            for (var i = 1; i < savesEach; i++)
            {
                role.Name = $"{role.Id} {i}";
                await Save(context);
            }
            return role.Id;
        }, TestContext.Current.CancellationToken)));
        await saveMode;

        // assert
        var names = await GetContext(x => x.Roles.WhereNotDeleted().Where(r => ids.Contains(r.Id)).Select(r => r.Name).ToListAsync(TestContext.Current.CancellationToken));
        names.Should().BeEquivalentTo(ids.Select(x => $"{x} {savesEach - 1}"));
    }

    #region the mode
    private async Task SetMode(SystemMode? mode, string message = Message)
    {
        await using var scope = ServiceProvider.CreateAsyncScope();
        await SetMode(scope.ServiceProvider.GetRequiredService<ApplicationDbContext>(), mode, message);
    }

    private static async Task SetMode(ApplicationDbContext context, SystemMode? mode, string message = Message)
    {
        var status = await context.SystemStatuses.AsTracking().SingleOrDefaultAsync(TestContext.Current.CancellationToken);
        if (mode == null)
        {
            if (status != null) context.SystemStatuses.Remove(status);
        }
        else
        {
            if (status == null)
            {
                status = new() { Id = SystemStatus.SingleId };
                context.SystemStatuses.Add(status);
            }
            status.Mode = mode.Value;
            status.Message = message;
        }
        await Save(context);
    }

    private async Task<SystemMode> GetMode() => await GetContext(x => x.SystemStatuses.Select(s => s.Mode).SingleAsync(TestContext.Current.CancellationToken));
    #endregion

    // not every type here has soft delete, so this has the mark of IncludingDeletedUnchecked instead of that method
    private async Task<bool> Exists<T>(Guid id) where T : class, Domain.Common.Interfaces.IReadOnlyGuidId
        => await GetContext(x => x.Set<T>().IgnoreQueryFilters([SoftDeleteQueries.IncludingDeletedMark]).AnyAsync(e => e.Id == id, TestContext.Current.CancellationToken));

    private async Task<T> GetContext<T>(Func<ApplicationDbContext, Task<T>> query)
    {
        await using var scope = ServiceProvider.CreateAsyncScope();
        return await query(scope.ServiceProvider.GetRequiredService<ApplicationDbContext>());
    }

    private async Task<TestHost> NewHost(string[]? commandLineArgs = null, Action<DbContextOptionsBuilder>? configure = null)
    {
        var result = new TestHost();
        await result.InitializeAsync(new()
        {
            CommandLineArgs = commandLineArgs,
            RegisterServices = (services, _) => services.AddApplicationDbContext(dbProvider: DbProvider.ToString(), connectionString: _testDatabase.GetConnectionString(), configure: (_, options) => configure?.Invoke(options)),
        });
        return result;
    }

    private static Role NewRole(ApplicationDbContext context)
    {
        var id = context.CreateSequentialGuid();
        return new() { Id = id, Name = $"{id}" };
    }

    private static UserListPreference NewPreference(ApplicationDbContext context)
    {
        var id = context.CreateSequentialGuid();
        return new() { Id = id, List = $"{id}", UserId = TestUsers.User01Active.Id };
    }

    private static async Task Save(ApplicationDbContext context, bool useAsync = true)
    {
        if (useAsync) await context.SaveChangesAsync(TestContext.Current.CancellationToken);
#pragma warning disable S6966 // the interceptor has its own code for each
        else context.SaveChanges();
#pragma warning restore S6966
    }

    private static void AssertNoTransactionLeft(ApplicationDbContext context)
    {
        context.Database.CurrentTransaction.Should().BeNull();
        context.Database.GetDbConnection().State.Should().Be(ConnectionState.Closed);
    }

    private sealed class RepeatOnceStrategy(ExecutionStrategyDependencies dependencies, Action beforeRepeating) : ExecutionStrategy(dependencies, maxRetryCount: 1, maxRetryDelay: TimeSpan.Zero)
    {
        protected override bool ShouldRetryOn(Exception exception) => exception is TimeoutException;

        protected override void OnRetry() => beforeRepeating();
    }

    private sealed class FailFirstInsert(Exception exception) : DbCommandInterceptor
    {
        private bool _failed;

        public override InterceptionResult<DbDataReader> ReaderExecuting(DbCommand command, CommandEventData eventData, InterceptionResult<DbDataReader> result)
        {
            FailOnce(command);
            return base.ReaderExecuting(command, eventData, result);
        }

        public override ValueTask<InterceptionResult<DbDataReader>> ReaderExecutingAsync(DbCommand command, CommandEventData eventData, InterceptionResult<DbDataReader> result, CancellationToken cancellationToken = default)
        {
            FailOnce(command);
            return base.ReaderExecutingAsync(command, eventData, result, cancellationToken);
        }

        private void FailOnce(DbCommand command)
        {
            if (_failed || !command.CommandText.Contains("INSERT INTO", StringComparison.Ordinal)) return;
            _failed = true;
            throw exception;
        }
    }
}
