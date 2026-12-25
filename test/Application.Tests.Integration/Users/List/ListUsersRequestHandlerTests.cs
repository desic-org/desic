using AwesomeAssertions;
using Desic.Application.Common;
using Desic.Application.Common.Models;
using Desic.Application.Users;
using Desic.Application.Users.List;
using Desic.Domain.Authorization;
using Desic.Domain.Roles;
using Desic.Domain.Users;
using Desic.Infrastructure.Data.TestData.Users;
using Desic.Testing.Integration.Db;
using DispatchR;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.Extensions.DependencyInjection;
using System.Collections.Concurrent;
using System.Diagnostics;

namespace Desic.Application.Tests.Integration.Users.List;

public class ListUsersRequestHandlerTests(SeededAppDatabase testDatabase) : TestHostDependencyTests(testDatabase), IClassFixture<SeededAppDatabase>
{
    // also verifies that the database accepts each property together with the id that is added at the end, including the id itself
    [Theory]
    [InlineData(UsersOrderingProperty.CreatedOn)]
    [InlineData(UsersOrderingProperty.DeletedOn)]
    [InlineData(UsersOrderingProperty.Id)]
    [InlineData(UsersOrderingProperty.IsActive)]
    [InlineData(UsersOrderingProperty.ModifiedOn)]
    [InlineData(UsersOrderingProperty.Username)]
    public async Task ListUsersRequestSend_OnePerPage_EveryUserReturnedOnceExceptDeleted(UsersOrderingProperty property)
    {
        // arrange
        var orderingMethod = new OrderingMethod<UsersOrderingProperty> { OrderBy = [new() { Ascending = false, Property = property }] };
        var all = (await Send(new ListUsersRequest { CurrentUser = TestCallers.Nobody, OrderingMethod = orderingMethod, Pagination = new Pagination { Count = 100, IncludeTotalCount = true } })).Value;

        // act
        var ids = new List<Guid>();
        for (var i = 0; i < all.TotalCount; ++i)
        {
            var page = await Send(new ListUsersRequest { CurrentUser = TestCallers.Nobody, OrderingMethod = orderingMethod, Pagination = new Pagination { Count = 1, StartIndex = i } });
            ids.Add(page.Value.Items.Should().ContainSingle().Which.Id);
        }

        // assert
        ids.Should().OnlyHaveUniqueItems().And.Equal(all.Items.Select(x => x.Id));
        ids.Should().Contain(TestUsers.User01Active.Id).And.NotContain(TestUsers.User03DeletedInactive.Id);
    }

    [Fact]
    public async Task ListUsersRequestSend_FilteredAndOrderedByTwoProperties_ExpectedUsers()
    {
        // arrange
        var request = new ListUsersRequest
        {
            CurrentUser = TestCallers.Nobody,
            Filter = new UsersFilter { UsernameContains = "predefined-" },
            OrderingMethod = new() { OrderBy = [new() { Property = UsersOrderingProperty.IsActive }, new() { Ascending = false, Property = UsersOrderingProperty.CreatedOn }] },
        };
        var expected = new[] { TestUsers.User02Inactive, TestUsers.User05Active, TestUsers.User04Active, TestUsers.User01Active };
        var displayNames = new Dictionary<Guid, string> { [TestUsers.User01Active.Id] = "Predefined User 1", [TestUsers.User02Inactive.Id] = "Predefined User 2", [TestUsers.User04Active.Id] = "Predefined User 4", [TestUsers.User05Active.Id] = "Predefined User 5" };

        // act
        var result = await Send(request);

        // assert
        result.Value.Items.Should().BeEquivalentTo(expected.Select(x => new UserView(x) { IsActive = x.IsActive, PersonId = x.PersonId, DisplayName = displayNames[x.Id], Username = x.Username }), x => x.WithStrictOrdering());
    }

    [Fact]
    public async Task ListUsersRequestSend_UsernameWithOtherCapitals_UserFound()
    {
        var result = await Send(new ListUsersRequest { CurrentUser = TestCallers.Nobody, Filter = new UsersFilter { Username = TestUsers.User01Active.Username.ToUpperInvariant() } });
        result.Value.Items.Should().ContainSingle().Which.Id.Should().Be(TestUsers.User01Active.Id);
    }

    [Fact]
    public async Task ListUsersRequestSend_UsernameContainsOtherCapitals_UserFound()
    {
        var result = await Send(new ListUsersRequest { CurrentUser = TestCallers.Nobody, Filter = new UsersFilter { UsernameContains = TestUsers.User01Active.Username.ToUpperInvariant() } });
        result.Value.Items.Should().ContainSingle().Which.Id.Should().Be(TestUsers.User01Active.Id);
    }

    [Fact]
    public async Task ListUsersRequestSend_UsernameContainsTooLong_ValidationError()
        => (await Send(new ListUsersRequest { CurrentUser = TestCallers.Nobody, Filter = new UsersFilter { UsernameContains = new string('a', User.MaxLengthUsername + 1) } })).Error.Should().BeOfType<ValidationError>();

    // SQL Server makes and keeps a plan for every id that is in the text of a query, so an id that someone makes up may never get there
    [Fact]
    public async Task ListUsersRequestSend_RoleIds_OnlyIdsOfExistingRolesInTextOfQuery()
    {
        // arrange
        var (existingId, unknownId) = (SystemRoles.Administrator.Id, Guid.CreateVersion7());
        var queries = new ConcurrentQueue<string>(); // also those of other tests
        using var commands = new Observer<KeyValuePair<string, object?>>(x =>
        {
            if (x.Value is CommandEventData data && x.Key == RelationalEventId.CommandExecuting.Name) queries.Enqueue(data.Command.CommandText);
        });
        using var listeners = new Observer<DiagnosticListener>(x =>
        {
            if (x.Name == DbLoggerCategory.Name) commands.SubscribeTo(x);
        });
        listeners.SubscribeTo(DiagnosticListener.AllListeners);
        var caller = TestCallers.Nobody with { Permissions = new HashSet<string> { Permissions.Users.ReadAccess } };

        // act
        var result = await Send(new ListUsersRequest { CurrentUser = caller, Filter = new UsersFilter { RoleId = [unknownId, existingId] } });

        // assert
        result.IsSuccess.Should().BeTrue();
        queries.Should().Contain(x => x.Contains(existingId.ToString(), StringComparison.OrdinalIgnoreCase)).And.NotContain(x => x.Contains(unknownId.ToString(), StringComparison.OrdinalIgnoreCase));
    }

    [Fact]
    public async Task ListUsersRequestSend_SamePropertyTwice_ValidationError()
        => (await Send(new ListUsersRequest { CurrentUser = TestCallers.Nobody, OrderingMethod = new() { OrderBy = [new(), new()] } })).Error.Should().BeOfType<ValidationError>();

    private async Task<Result<ListUsersResult>> Send(ListUsersRequest request)
        => await ServiceProvider.GetRequiredService<IMediator>().Send(request, TestContext.Current.CancellationToken);

    private sealed class Observer<T>(Action<T> onNext) : IObserver<T>, IDisposable
    {
        private readonly ConcurrentQueue<IDisposable> _subscriptions = [];

        public void SubscribeTo(IObservable<T> source) => _subscriptions.Enqueue(source.Subscribe(this));
        public void OnNext(T value) => onNext(value);
        public void OnCompleted() { }
        public void OnError(Exception error) { }

        public void Dispose()
        {
            foreach (var x in _subscriptions) x.Dispose();
        }
    }
}
