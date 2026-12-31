using AwesomeAssertions;
using Desic.Application.Common;
using Desic.Application.Common.Infrastructure;
using Desic.Application.Common.Interfaces;
using Desic.Application.People.Create;
using Desic.Domain.People;
using Desic.Testing.Integration.Db;
using DispatchR;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace Desic.Application.Tests.Integration.People.Create;

public class CreatePersonRequestHandlerTests(SeededAppDatabase testDatabase) : TestHostDependencyTests(testDatabase), IClassFixture<SeededAppDatabase>
{
    [Fact]
    public async Task Send_ValidRequest_StoredWithoutUserAndWithSourceUser()
    {
        // arrange
        var request = new CreatePersonRequest { Model = new CreatePerson { DisplayName = "Created Contact", GivenName = "Created", FamilyName = "Contact", Locale = "nl-NL", TimeZone = "Europe/Amsterdam" }, ReturnRepresentation = true };
        await using var scope = ServiceProvider.CreateAsyncScope();

        // act
        var result = await scope.ServiceProvider.GetRequiredService<IMediator>().Send(request, TestContext.Current.CancellationToken);

        // assert
        result.IsSuccess.Should().BeTrue();
        await using var readScope = ServiceProvider.CreateAsyncScope();
        var dbContext = readScope.ServiceProvider.GetRequiredService<IApplicationDbContext>();
        var stored = await dbContext.People.WhereNotDeleted().SingleAsync(x => x.Id == result.Value.Id, TestContext.Current.CancellationToken);
        stored.DisplayName.Should().Be("Created Contact");
        stored.Locale.Should().Be("nl-NL");
        stored.Version.Should().Be(result.Value.Version).And.NotBe(Guid.Empty);
        new[] { stored.DisplayNameSource, stored.GivenNameSource, stored.FamilyNameSource, stored.LocaleSource, stored.TimeZoneSource }.Should().AllBeEquivalentTo(ValueSource.User);
        (await dbContext.Users.WhereNotDeleted().AnyAsync(x => x.PersonId == stored.Id, TestContext.Current.CancellationToken)).Should().BeFalse();
    }

    [Fact]
    public async Task Send_TimeZoneWithOtherCapitals_ValidationErrorAndPersonNotCreated()
    {
        // arrange
        const string displayName = "Other Capitals";
        await using var scope = ServiceProvider.CreateAsyncScope();

        // act
        var result = await scope.ServiceProvider.GetRequiredService<IMediator>().Send(new CreatePersonRequest { Model = new CreatePerson { DisplayName = displayName, TimeZone = "europe/amsterdam" } }, TestContext.Current.CancellationToken);

        // assert
        result.Error.Should().BeOfType<ValidationError>().Which.Failures.Keys.Should().Equal(nameof(CreatePerson.TimeZone));
        (await scope.ServiceProvider.GetRequiredService<IApplicationDbContext>().People.WhereNotDeleted().AnyAsync(x => x.DisplayName == displayName, TestContext.Current.CancellationToken)).Should().BeFalse();
    }

    [Fact]
    public async Task Send_DisplayNameNull_ValidationErrorAndPersonNotCreated()
    {
        // arrange
        const string givenName = "Without Display Name";
        var request = new CreatePersonRequest { Model = new CreatePerson { DisplayName = null!, GivenName = givenName } };
        await using var scope = ServiceProvider.CreateAsyncScope();

        // act
        var result = await scope.ServiceProvider.GetRequiredService<IMediator>().Send(request, TestContext.Current.CancellationToken);

        // assert
        // validated by the ValidationBehavior mediator pipeline before reaching the handler
        result.Error.Should().BeOfType<ValidationError>().Which.Failures.Should().ContainKey(nameof(CreatePerson.DisplayName));
        var dbContext = scope.ServiceProvider.GetRequiredService<IApplicationDbContext>();
        (await dbContext.People.WhereNotDeleted().AnyAsync(x => x.GivenName == givenName, TestContext.Current.CancellationToken)).Should().BeFalse();
    }
}
