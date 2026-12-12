using AwesomeAssertions;
using Desic.Api.Common;
using Desic.Application.Common.Infrastructure;
using Desic.Application.People.SyncFromLogin;
using Desic.Application.Users;
using Desic.Application.Users.Register;
using Desic.Domain.EmailAddresses;
using Desic.Domain.People;
using Desic.Domain.UserIdentities;
using Desic.Domain.Users;
using Desic.Infrastructure.Data;
using Desic.Infrastructure.Data.TestData.Users;
using Desic.Testing.Integration.Db;
using Desic.Testing.Integration.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Testing;
using System.Net;

namespace Desic.Api.Tests.Functional.Controllers.V1;

public class MeControllerTests(SeededAppDatabase testDatabase, ITestOutputHelper output) : TestWebAppDependencyTests(testDatabase, output, authenticated: false), IClassFixture<SeededAppDatabase>
{
    private const string RequestUri = "/v1/me";

    [Fact]
    public async Task Register_ValidRequest_Status201WithUserCreatedByItselfAndRelativeLocation()
    {
        // arrange
        const string username = "register-valid";

        // act
        var response = await HttpClient.SendAsyncAndReadResponseAsJson<UserModel>(request: NewRequest("valid-subject", username), output: Output);

        // assert
        response.StatusCode.Should().Be(HttpStatusCode.Created);
        response.Content.Should().NotBeNull();
        response.Content.Username.Should().Be(username);
        response.Content.PersonId.Should().NotBeEmpty();
        response.Content.DisplayName.Should().BeNull(); // the new person is empty
        response.Content.Created.By.Id.Should().Be(response.Content.Id);
        response.Content.Created.By.Name.Should().Be(username);
        response.Content.Created.By.Type.Key.Should().Be(User.ClassEntityType.Key);
        response.Message.Headers.Location!.OriginalString.Should().Be("/v1/me"); // which new users can read, unlike /v1/users/{id}
    }

    [Fact]
    public async Task Register_TokenWithProfileClaims_PersonAndRowsFilledAndDisplayNameInMe()
    {
        // arrange
        var subject = NewSubject();
        var claims = new Dictionary<string, object>
        {
            ["name"] = "Ann Smith",
            ["given_name"] = "Ann",
            ["family_name"] = "Smith",
            ["locale"] = "en_GB", // the underscore is normalized
            ["zoneinfo"] = "Europe/London",
            ["email"] = "ann@example.com",
            ["email_verified"] = true, // a json boolean
            ["phone_number"] = "+1 (555) 010-0100",
            ["phone_number_verified"] = "true", // a string, as dotnet user-jwts creates it
        };

        // act
        var response = await HttpClient.SendAsyncAndReadResponseAsJson<UserModel>(request: NewRequest(subject, "register-profile", claims), output: Output);

        // assert
        response.StatusCode.Should().Be(HttpStatusCode.Created);
        response.Content.Should().NotBeNull();
        response.Content.DisplayName.Should().Be("Ann Smith");
        var me = await HttpClient.SendAsyncAndReadResponseAsJson<UserModel>(request: new FluentHttpRequest(HttpMethod.Get, RequestUri).SetAuthorizationHeader("Bearer", TestTokens.Create(subject: subject, claims: claims)), output: Output); // the same claims: a token without them would release the values once its iat is a second later
        me.Content.Should().NotBeNull();
        me.Content.DisplayName.Should().Be("Ann Smith");
        await using var scope = Services.CreateAsyncScope();
        var dbContext = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        var person = await dbContext.People.SingleAsync(x => x.Id == response.Content.PersonId, TestContext.Current.CancellationToken);
        person.GivenName.Should().Be("Ann");
        person.GivenNameSource.Should().Be(ValueSource.IdentityProvider);
        person.FamilyName.Should().Be("Smith");
        person.FamilyNameSource.Should().Be(ValueSource.IdentityProvider);
        person.Locale.Should().Be("en-GB");
        person.LocaleSource.Should().Be(ValueSource.IdentityProvider);
        person.TimeZone.Should().Be("Europe/London");
        person.TimeZoneSource.Should().Be(ValueSource.IdentityProvider);
        var email = await dbContext.EmailAddresses.SingleAsync(x => x.PersonId == person.Id, TestContext.Current.CancellationToken);
        email.Address.Should().Be("ann@example.com");
        email.IsVerified.Should().BeTrue();
        email.IsPrimary.Should().BeTrue();
        email.Source.Should().Be(ValueSource.IdentityProvider);
        var phone = await dbContext.PhoneNumbers.SingleAsync(x => x.PersonId == person.Id, TestContext.Current.CancellationToken);
        phone.Number.Should().Be("+15550100100");
        phone.IsVerified.Should().BeTrue();
        phone.IsPrimary.Should().BeTrue();
    }

    [Theory]
    [InlineData(null, false)] // no claim
    [InlineData("false", false)]
    [InlineData("yes", false)]
    [InlineData("True", true)]
    public async Task Register_EmailVerifiedClaimAsString_VerifiedOnlyWhenBoolean(string? claim, bool expected)
    {
        // arrange
        var subject = NewSubject();
        var claims = new Dictionary<string, object> { ["email"] = "ann@example.com" };
        if (claim != null) claims["email_verified"] = claim;

        // act
        var response = await HttpClient.SendAsyncAndReadResponseAsJson<UserModel>(request: NewRequest(subject, $"register-{subject}", claims), output: Output);

        // assert
        response.StatusCode.Should().Be(HttpStatusCode.Created);
        await using var scope = Services.CreateAsyncScope();
        var dbContext = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        var email = await dbContext.EmailAddresses.SingleAsync(x => x.PersonId == response.Content!.PersonId, TestContext.Current.CancellationToken);
        email.IsVerified.Should().Be(expected);
        email.IsPrimary.Should().BeTrue();
    }

    [Fact]
    public async Task Register_InvalidProfileValues_DroppedAndStatus201()
    {
        // arrange
        var subject = NewSubject();
        var claims = new Dictionary<string, object> { ["locale"] = "not a locale!", ["name"] = "Ann Smith", ["email"] = "not an email", ["phone_number"] = "12345" };

        // act
        var response = await HttpClient.SendAsyncAndReadResponseAsJson<UserModel>(request: NewRequest(subject, $"register-{subject}", claims), output: Output);

        // assert
        response.StatusCode.Should().Be(HttpStatusCode.Created);
        response.Content.Should().NotBeNull();
        response.Content.DisplayName.Should().Be("Ann Smith");
        await using var scope = Services.CreateAsyncScope();
        var dbContext = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        var person = await dbContext.People.SingleAsync(x => x.Id == response.Content.PersonId, TestContext.Current.CancellationToken);
        person.Locale.Should().BeNull();
        (await dbContext.EmailAddresses.AnyAsync(x => x.PersonId == person.Id, TestContext.Current.CancellationToken)).Should().BeFalse();
        (await dbContext.PhoneNumbers.AnyAsync(x => x.PersonId == person.Id, TestContext.Current.CancellationToken)).Should().BeFalse();
    }

    [Fact]
    public async Task Get_UserWithDisplayName_Status200WithPersonIdAndDisplayName()
    {
        // arrange
        var request = new FluentHttpRequest(HttpMethod.Get, RequestUri).SetAuthorizationHeader("Bearer", TestTokens.Create(subject: TestTokens.SubjectActiveUser));

        // act
        var response = await HttpClient.SendAsyncAndReadResponseAsJson<UserModel>(request: request, output: Output);

        // assert
        response.StatusCode.Should().Be(HttpStatusCode.OK);
        response.Content.Should().NotBeNull();
        response.Content.PersonId.Should().Be(TestUsers.User01Active.PersonId);
        response.Content.DisplayName.Should().Be("Predefined User 1");
    }

    [Fact]
    public async Task Get_AfterRegistering_Status200AndRegisteredUserReturned()
    {
        // arrange
        const string subject = "get-subject";
        var registered = await HttpClient.SendAsyncAndReadResponseAsJson<UserModel>(request: NewRequest(subject, "register-get"), output: Output);
        var request = new FluentHttpRequest(HttpMethod.Get, RequestUri).SetAuthorizationHeader("Bearer", TestTokens.Create(subject: subject));

        // act
        var response = await HttpClient.SendAsyncAndReadResponseAsJson<UserModel>(request: request, output: Output);

        // assert
        response.StatusCode.Should().Be(HttpStatusCode.OK);
        response.Content.Should().NotBeNull();
        response.Content.Id.Should().Be(registered.Content!.Id);
    }

    [Theory]
    [InlineData(TestTokens.SubjectInactiveUser)]
    [InlineData(TestTokens.SubjectDeletedUser)]
    public async Task Register_LoginOfDisabledOrDeletedUser_Status409(string subject)
        => (await HttpClient.SendAsyncAndReadResponseAsString(request: NewRequest(subject, $"register-{subject}"), output: Output)).StatusCode.Should().Be(HttpStatusCode.Conflict);

    [Fact]
    public async Task Register_SameLoginTwice_Status409()
    {
        // arrange
        const string subject = "twice-subject";
        (await HttpClient.SendAsyncAndReadResponseAsString(request: NewRequest(subject, "register-first"), output: Output)).StatusCode.Should().Be(HttpStatusCode.Created);

        // act
        var response = await HttpClient.SendAsyncAndReadResponseAsJson<ProblemDetails>(request: NewRequest(subject, "register-second"), output: Output);

        // assert
        response.StatusCode.Should().Be(HttpStatusCode.Conflict);
    }

    [Fact]
    public async Task Register_UsernameExists_Status409()
        => (await HttpClient.SendAsyncAndReadResponseAsString(request: NewRequest("username-exists-subject", TestUsers.User01Active.Username), output: Output)).StatusCode.Should().Be(HttpStatusCode.Conflict);

    [Fact]
    public async Task Register_InvalidUsername_Status400()
    {
        // act
        var response = await HttpClient.SendAsyncAndReadResponseAsJson<ValidationProblemDetails>(request: NewRequest("invalid-username-subject", "invalid username"), output: Output);

        // assert
        response.StatusCode.Should().Be(HttpStatusCode.BadRequest);
        response.Content.Should().NotBeNull();
        response.Content.Errors.Should().ContainKey(nameof(RegisterUser.Username)); // keyed as in the request body
    }

    [Fact]
    public async Task Register_NoToken_Status401()
    {
        // arrange
        var request = new FluentHttpRequest(HttpMethod.Post, RequestUri).SetJsonContent(new RegisterUser { Username = "register-no-token" });

        // act
        var response = await HttpClient.SendAsyncAndReadResponseAsString(request: request, output: Output);

        // assert
        response.StatusCode.Should().Be(HttpStatusCode.Unauthorized);
    }

    [Fact]
    public async Task Get_NewerTokenWithOtherName_PersonRefreshedAndIssueTimeStored()
    {
        // arrange
        var subject = NewSubject();
        var registered = await Register(subject, Claims(name: "Old Name"), Base);

        // act
        var response = await Get(subject, Claims(name: "New Name"), Base.AddSeconds(10));

        // assert
        response.StatusCode.Should().Be(HttpStatusCode.OK);
        response.Content.Should().NotBeNull();
        response.Content.DisplayName.Should().Be("New Name");
        (await GetPerson(registered.PersonId)).DisplayNameSource.Should().Be(ValueSource.IdentityProvider);
        (await GetIdentity(subject)).ProfileTokenIssuedOn.Should().Be(Base.AddSeconds(10)); // the iat reaches the api
        SyncLogRecords().Should().ContainSingle(x => x.Level == LogLevel.Information); // the collector records the request, so the absence of an error below means something
        AssertNoSyncError();
    }

    [Fact]
    public async Task Get_SameTokenAgain_NothingWritten()
    {
        // arrange
        var subject = NewSubject();
        var registered = await Register(subject, Claims(name: "Old Name"), Base);
        (await Get(subject, Claims(name: "New Name"), Base.AddSeconds(10))).StatusCode.Should().Be(HttpStatusCode.OK);
        var person = await GetPerson(registered.PersonId);
        var identity = await GetIdentity(subject);
        var logged = SyncLogRecords().Count;

        // act
        for (var i = 0; i < 3; i++) (await Get(subject, Claims(name: "New Name"), Base.AddSeconds(10))).StatusCode.Should().Be(HttpStatusCode.OK);

        // assert
        var after = await GetPerson(registered.PersonId);
        after.Version.Should().Be(person.Version);
        after.ModifiedOn.Should().Be(person.ModifiedOn);
        var identityAfter = await GetIdentity(subject);
        identityAfter.ProfileHash.Should().Be(identity.ProfileHash);
        identityAfter.ProfileTokenIssuedOn.Should().Be(identity.ProfileTokenIssuedOn);
        SyncLogRecords().Should().HaveCount(logged);
    }

    [Fact]
    public async Task Get_NewerAndOlderTokensAlternating_AppliedOnceAndNewerValuesKept()
    {
        // arrange
        var subject = NewSubject();
        var registered = await Register(subject, Claims(name: "Registered Name", email: "registered@example.com"), Base);
        (await Get(subject, Claims(name: "Newer Name", email: "newer@example.com"), Base.AddSeconds(10))).StatusCode.Should().Be(HttpStatusCode.OK);
        var version = (await GetPerson(registered.PersonId)).Version;

        // act
        for (var i = 0; i < 10; i++)
        {
            var newer = i % 2 == 0;
            (await Get(subject, newer ? Claims(name: "Newer Name", email: "newer@example.com") : Claims(name: "Older Name", email: "older@example.com"), newer ? Base.AddSeconds(10) : Base.AddSeconds(5)))
                .StatusCode.Should().Be(HttpStatusCode.OK);
        }

        // assert
        var person = await GetPerson(registered.PersonId);
        person.Version.Should().Be(version);
        person.DisplayName.Should().Be("Newer Name");
        (await GetEmailAddresses(registered.PersonId)).Select(x => x.Address).Should().BeEquivalentTo("registered@example.com", "newer@example.com"); // one row of the registration and one new one
        SyncLogRecords().Should().ContainSingle(); // one sync
        AssertNoSyncError();
    }

    [Fact]
    public async Task Get_TwoTokensIssuedInTheSameSecondAlternating_FirstAppliedStays()
    {
        // arrange
        var subject = NewSubject();
        var registered = await Register(subject, Claims(name: "Registered Name"), Base);
        (await Get(subject, Claims(name: "First Name"), Base.AddSeconds(10))).StatusCode.Should().Be(HttpStatusCode.OK);
        var version = (await GetPerson(registered.PersonId)).Version;

        // act
        for (var i = 0; i < 10; i++) (await Get(subject, Claims(name: i % 2 == 0 ? "Second Name" : "First Name"), Base.AddSeconds(10))).StatusCode.Should().Be(HttpStatusCode.OK);

        // assert
        var person = await GetPerson(registered.PersonId);
        person.DisplayName.Should().Be("First Name");
        person.Version.Should().Be(version);
        SyncLogRecords().Should().ContainSingle();
        AssertNoSyncError();
    }

    [Fact]
    public async Task Get_EmailRemovedFromToken_RowKeptAsTheUsersAndUnverified()
    {
        // arrange
        var subject = NewSubject();
        var registered = await Register(subject, Claims(email: "ann@example.com", emailVerified: true), Base);

        // act
        (await Get(subject, Claims(), Base.AddSeconds(10))).StatusCode.Should().Be(HttpStatusCode.OK);

        // assert
        var email = (await GetEmailAddresses(registered.PersonId)).Should().ContainSingle().Which;
        email.Address.Should().Be("ann@example.com");
        email.Source.Should().Be(ValueSource.User);
        email.IsVerified.Should().BeFalse();
        email.DeletedOn.Should().BeNull();
        AssertNoSyncError();
    }

    [Fact]
    public async Task Get_EmailChangedInToken_OldRowSoftDeletedAndNewRowAdded()
    {
        // arrange
        var subject = NewSubject();
        var registered = await Register(subject, Claims(email: "old@example.com"), Base);

        // act
        (await Get(subject, Claims(email: "new@example.com"), Base.AddSeconds(10))).StatusCode.Should().Be(HttpStatusCode.OK);

        // assert
        var emails = await GetEmailAddresses(registered.PersonId);
        emails.Should().HaveCount(2);
        emails.Single(x => x.Address == "old@example.com").DeletedOn.Should().NotBeNull();
        var added = emails.Single(x => x.Address == "new@example.com");
        added.DeletedOn.Should().BeNull();
        added.Source.Should().Be(ValueSource.IdentityProvider);
        AssertNoSyncError();
    }

    [Fact]
    public async Task Get_SecondLoginWithOtherValues_EachLoginAppliedOnceAndRepeatingThemWritesNothing()
    {
        // arrange
        var subject = NewSubject();
        var otherSubject = NewSubject();
        var registered = await Register(subject, Claims(name: "Name A"), Base);
        await using (var scope = Services.CreateAsyncScope())
        {
            var dbContext = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
            dbContext.UserIdentities.Add(new UserIdentity { Id = dbContext.CreateSequentialGuid(), Issuer = TestTokens.Issuer, Subject = otherSubject, UserId = registered.Id });
            await dbContext.SaveChangesAsync(TestContext.Current.CancellationToken);
        }

        // the second login has no state yet, so its first request applies its values
        (await Get(otherSubject, Claims(name: "Name B"), Base.AddSeconds(10))).Content!.DisplayName.Should().Be("Name B");
        var version = (await GetPerson(registered.PersonId)).Version;
        var logged = SyncLogRecords().Count;

        // act: switching between the logins with their unchanged tokens
        for (var i = 0; i < 6; i++)
        {
            var second = i % 2 == 0;
            (await Get(second ? otherSubject : subject, Claims(name: second ? "Name B" : "Name A"), second ? Base.AddSeconds(10) : Base)).StatusCode.Should().Be(HttpStatusCode.OK);
        }

        // assert
        var person = await GetPerson(registered.PersonId);
        person.Version.Should().Be(version);
        person.DisplayName.Should().Be("Name B"); // the values applied last stay
        SyncLogRecords().Should().HaveCount(logged);
        AssertNoSyncError();
    }

    [Fact]
    public async Task Get_SecondLoginWithoutProfileClaims_ValuesOfTheFirstLoginKept()
    {
        // arrange
        var subject = NewSubject();
        var otherSubject = NewSubject();
        var registered = await Register(subject, Claims(name: "Name A", email: "a@example.com", emailVerified: true), Base);
        await using (var scope = Services.CreateAsyncScope())
        {
            var dbContext = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
            dbContext.UserIdentities.Add(new UserIdentity { Id = dbContext.CreateSequentialGuid(), Issuer = TestTokens.Issuer, Subject = otherSubject, UserId = registered.Id });
            await dbContext.SaveChangesAsync(TestContext.Current.CancellationToken);
        }

        var version = (await GetPerson(registered.PersonId)).Version;

        // act
        (await Get(otherSubject, Claims(), Base.AddSeconds(10))).StatusCode.Should().Be(HttpStatusCode.OK);

        // assert
        (await GetPerson(registered.PersonId)).Version.Should().Be(version);
        var email = (await GetEmailAddresses(registered.PersonId)).Should().ContainSingle().Which;
        email.Source.Should().Be(ValueSource.IdentityProvider);
        email.IsVerified.Should().BeTrue();
        (await GetIdentity(otherSubject)).ProfileHash.Should().BeNull();
        AssertNoSyncError();
    }

    private static readonly DateTime Base = new(DateTime.UtcNow.AddMinutes(-30).Ticks / TimeSpan.TicksPerSecond * TimeSpan.TicksPerSecond, DateTimeKind.Utc); // whole seconds, like the iat

    private static Dictionary<string, object> Claims(string? name = null, string? email = null, bool emailVerified = false)
    {
        var claims = new Dictionary<string, object>();
        if (name != null) claims["name"] = name;
        if (email != null)
        {
            claims["email"] = email;
            claims["email_verified"] = emailVerified;
        }

        return claims;
    }

    private async Task<UserModel> Register(string subject, IReadOnlyDictionary<string, object> claims, DateTime issuedAt)
    {
        var request = new FluentHttpRequest(HttpMethod.Post, RequestUri).SetJsonContent(new RegisterUser { Username = subject }).SetAuthorizationHeader("Bearer", TestTokens.Create(subject: subject, claims: claims, issuedAt: issuedAt));
        var response = await HttpClient.SendAsyncAndReadResponseAsJson<UserModel>(request: request, output: Output);
        response.StatusCode.Should().Be(HttpStatusCode.Created);
        return response.Content!;
    }

    private Task<ObjectHttpResponse<UserModel>> Get(string subject, IReadOnlyDictionary<string, object> claims, DateTime issuedAt)
        => HttpClient.SendAsyncAndReadResponseAsJson<UserModel>(
            request: new FluentHttpRequest(HttpMethod.Get, RequestUri).SetAuthorizationHeader("Bearer", TestTokens.Create(subject: subject, claims: claims, issuedAt: issuedAt)), output: Output);

    private async Task<Person> GetPerson(Guid id)
    {
        await using var scope = Services.CreateAsyncScope();
        return await scope.ServiceProvider.GetRequiredService<ApplicationDbContext>().People.SingleAsync(x => x.Id == id, TestContext.Current.CancellationToken);
    }

    private async Task<UserIdentity> GetIdentity(string subject)
    {
        await using var scope = Services.CreateAsyncScope();
        return await scope.ServiceProvider.GetRequiredService<ApplicationDbContext>().UserIdentities.SingleAsync(x => x.Subject == subject, TestContext.Current.CancellationToken);
    }

    // including the soft deleted ones
    private async Task<List<EmailAddress>> GetEmailAddresses(Guid personId)
    {
        await using var scope = Services.CreateAsyncScope();
        return await scope.ServiceProvider.GetRequiredService<ApplicationDbContext>().EmailAddresses.IgnoreSoftDeleteFilter().Where(x => x.PersonId == personId).ToListAsync(TestContext.Current.CancellationToken);
    }

    private List<FakeLogRecord> SyncLogRecords() => [.. Services.GetFakeLogCollector().GetSnapshot().Where(x => x.Category == typeof(SyncPersonFromLoginRequestHandler).FullName)];

    private void AssertNoSyncError()
        => Services.GetFakeLogCollector().GetSnapshot().Should().NotContain(x => x.Level >= LogLevel.Error && x.Category == typeof(RegisteredUserAuthorizationHandler).FullName);

    // every test that sends profile claims registers its own subject: the seeded logins and the other tests' logins must not get profile values
    private static string NewSubject() => $"profile-{Guid.CreateVersion7()}";

    private static FluentHttpRequest NewRequest(string subject, string username, IReadOnlyDictionary<string, object>? claims = null)
        => new FluentHttpRequest(HttpMethod.Post, RequestUri).SetJsonContent(new RegisterUser { Username = username }).SetAuthorizationHeader("Bearer", TestTokens.Create(subject: subject, claims: claims));
}
