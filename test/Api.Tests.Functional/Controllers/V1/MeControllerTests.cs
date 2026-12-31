using AwesomeAssertions;
using Desic.Api.Common;
using Desic.Application.Common.Infrastructure;
using Desic.Application.People;
using Desic.Application.People.SyncFromLogin;
using Desic.Application.People.Update;
using Desic.Application.People.UpdateContactDetails;
using Desic.Application.Users;
using Desic.Application.Users.Current;
using Desic.Application.Users.Register;
using Desic.Application.Users.SuggestUsername;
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
using System.Text.Json.Nodes;

namespace Desic.Api.Tests.Functional.Controllers.V1;

public class MeControllerTests(SeededAppDatabase testDatabase, ITestOutputHelper output) : TestWebAppDependencyTests(testDatabase, output, authenticated: false), IClassFixture<SeededAppDatabase>
{
    private const string RequestUri = "/v1/me";
    private const string SuggestionUri = $"{RequestUri}/username-suggestion";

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
        var person = await dbContext.People.WhereNotDeleted().SingleAsync(x => x.Id == response.Content.PersonId, TestContext.Current.CancellationToken);
        person.GivenName.Should().Be("Ann");
        person.GivenNameSource.Should().Be(ValueSource.IdentityProvider);
        person.FamilyName.Should().Be("Smith");
        person.FamilyNameSource.Should().Be(ValueSource.IdentityProvider);
        person.Locale.Should().Be("en-GB");
        person.LocaleSource.Should().Be(ValueSource.IdentityProvider);
        person.TimeZone.Should().Be("Europe/London");
        person.TimeZoneSource.Should().Be(ValueSource.IdentityProvider);
        var email = await dbContext.EmailAddresses.WhereNotDeleted().SingleAsync(x => x.PersonId == person.Id, TestContext.Current.CancellationToken);
        email.Address.Should().Be("ann@example.com");
        email.IsVerified.Should().BeTrue();
        email.IsPrimary.Should().BeTrue();
        email.Source.Should().Be(ValueSource.IdentityProvider);
        var phone = await dbContext.PhoneNumbers.WhereNotDeleted().SingleAsync(x => x.PersonId == person.Id, TestContext.Current.CancellationToken);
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
        var email = await dbContext.EmailAddresses.WhereNotDeleted().SingleAsync(x => x.PersonId == response.Content!.PersonId, TestContext.Current.CancellationToken);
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
        var person = await dbContext.People.WhereNotDeleted().SingleAsync(x => x.Id == response.Content.PersonId, TestContext.Current.CancellationToken);
        person.Locale.Should().BeNull();
        (await dbContext.EmailAddresses.WhereNotDeleted().AnyAsync(x => x.PersonId == person.Id, TestContext.Current.CancellationToken)).Should().BeFalse();
        (await dbContext.PhoneNumbers.WhereNotDeleted().AnyAsync(x => x.PersonId == person.Id, TestContext.Current.CancellationToken)).Should().BeFalse();
    }

    [Theory]
    [InlineData("nl-NL", "Asia/Calcutta", "nl-NL", "Asia/Calcutta")] // an old name, which Chrome reports and the list doesn't have
    [InlineData("not a locale!", "Asia//Calcutta", null, null)]
    public async Task Register_ValuesOfTheBrowser_Status201WithTheValidOnesInMe(string locale, string timeZone, string? expectedLocale, string? expectedTimeZone)
    {
        // arrange
        var subject = NewSubject();
        var request = new FluentHttpRequest(HttpMethod.Post, RequestUri).SetJsonContent(new RegisterUser { Username = subject, Locale = locale, TimeZone = timeZone }).SetAuthorizationHeader("Bearer", TestTokens.Create(subject: subject));

        // act
        var response = await HttpClient.SendAsyncAndReadResponseAsJson<UserModel>(request: request, output: Output);

        // assert
        response.StatusCode.Should().Be(HttpStatusCode.Created);
        var me = await GetMe(subject, null);
        (me.Locale, me.TimeZone).Should().Be((expectedLocale, expectedTimeZone));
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
    public async Task SuggestUsername_NewLogin_Status200WithUsernameToRegisterWith()
    {
        // arrange
        var subject = NewSubject();
        var claims = new Dictionary<string, object> { ["preferred_username"] = "José.Suggested@example.com", ["email"] = "other.address@example.com" };

        // act
        var response = await SuggestUsername(subject, claims);

        // assert
        response.StatusCode.Should().Be(HttpStatusCode.OK);
        response.Content!.Username.Should().Be("jose.suggested");
        var registered = await HttpClient.SendAsyncAndReadResponseAsJson<UserModel>(request: NewRequest(subject, response.Content.Username, claims), output: Output);
        registered.StatusCode.Should().Be(HttpStatusCode.Created);
        registered.Content!.Username.Should().Be("jose.suggested");
        registered.Content.DisplayName.Should().BeNull(); // the username of the login isn't saved anywhere else
    }

    // it says nothing about other users, and nothing about the login of the caller
    [Theory]
    [InlineData("never-registered")]
    [InlineData(TestTokens.SubjectActiveUser)]
    [InlineData(TestTokens.SubjectInactiveUser)]
    [InlineData(TestTokens.SubjectDeletedUser)]
    public async Task SuggestUsername_UsernameTakenOrFree_SameAnswerForEveryLogin(string subject)
    {
        // arrange: also the one of a deleted user, which stays in use
        var taken = new[] { TestUsers.User01Active.Username, TestUsers.User03DeletedInactive.Username };

        foreach (var username in new[] { "nobody.has.this", taken[0], taken[1] })
        {
            // act
            var response = await SuggestUsername(subject, new Dictionary<string, object> { ["preferred_username"] = username, ["email"] = "other.address@example.com" });

            // assert
            response.StatusCode.Should().Be(HttpStatusCode.OK);
            response.Content!.Username.Should().Be(username.ToLowerInvariant());
        }
    }

    public static TheoryData<object> UnusableClaims => ["", "jane", "jane.doe\uFFFE", new string('a', 10_000), 12345678, true, Array.Empty<string>(), new[] { "jane", "jane.doe" }, new Dictionary<string, object> { ["a"] = 1 }];

    [Theory]
    [InlineData(null)] // no claim
    [MemberData(nameof(UnusableClaims), DisableDiscoveryEnumeration = true)]
    public async Task SuggestUsername_NoUsableClaim_Status200WithoutUsername(object? value)
    {
        // arrange
        var claims = value == null ? [] : new Dictionary<string, object> { ["preferred_username"] = value };
        var request = new FluentHttpRequest(HttpMethod.Get, SuggestionUri).SetAuthorizationHeader("Bearer", TestTokens.Create(subject: NewSubject(), claims: claims));

        // act
        var response = await HttpClient.SendAsyncAndReadResponseAsString(request: request, output: Output);

        // assert
        response.StatusCode.Should().Be(HttpStatusCode.OK);
        response.Content.Should().Be("{}");
    }

    [Fact]
    public async Task SuggestUsername_TokenWithoutSubject_Status403()
    {
        // arrange
        var request = new FluentHttpRequest(HttpMethod.Get, SuggestionUri).SetAuthorizationHeader("Bearer", TestTokens.Create(subject: null, claims: new Dictionary<string, object> { ["preferred_username"] = "jane.doe" }));

        // act
        var response = await HttpClient.SendAsyncAndReadResponseAsJson<ProblemDetails>(request: request, output: Output);

        // assert
        response.StatusCode.Should().Be(HttpStatusCode.Forbidden);
        response.Content!.Detail.Should().Be("The access token does not identify a user");
        response.Content.Type.Should().NotBe(ProblemTypes.UserNotRegistered); // registering would not help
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

    [Fact]
    public async Task GetPerson_NewlyRegisteredUserWithoutPermissions_Status200WithOwnContactDetailsAndETag()
    {
        // arrange
        var subject = NewSubject();
        var claims = Claims(name: "Own Name", email: "own@example.com", emailVerified: true);
        var registered = await Register(subject, claims, Base);

        // act
        var response = await SendPerson<PersonModel>(HttpMethod.Get, subject, claims: claims);

        // assert
        response.StatusCode.Should().Be(HttpStatusCode.OK);
        response.Content!.Id.Should().Be(registered.PersonId);
        response.Content.DisplayName.Should().Be("Own Name");
        response.Content.EmailAddresses.Should().ContainSingle().Which.Address.Should().Be("own@example.com");
        response.Content.PhoneNumbers.Should().BeEmpty();
        response.Message.Headers.ETag.Should().NotBeNull();
        (await GetMe(subject, claims)).Permissions.Should().BeEmpty();
    }

    [Fact]
    public async Task UpdatePerson_NewlyRegisteredUser_Status200AndETagChanges()
    {
        // arrange
        var subject = NewSubject();
        var registered = await Register(subject, Claims(), Base);
        var etag = (await SendPerson<PersonModel>(HttpMethod.Get, subject)).Message.Headers.ETag!.ToString();

        // act
        var response = await SendPerson<PersonModel>(HttpMethod.Put, subject, body: new UpdatePerson { DisplayName = "Changed", Locale = "nl-NL" }, etag: etag);

        // assert
        response.StatusCode.Should().Be(HttpStatusCode.OK);
        response.Content!.Id.Should().Be(registered.PersonId);
        response.Content.DisplayName.Should().Be("Changed");
        response.Message.Headers.ETag!.ToString().Should().NotBe(etag);
        (await GetPerson(registered.PersonId)).Locale.Should().Be("nl-NL");
        (await GetMe(subject, null)).DisplayName.Should().Be("Changed");
    }

    [Fact]
    public async Task UpdatePerson_UnknownLocaleAndTimeZone_Status400KeyedByBoth()
    {
        // arrange
        var subject = NewSubject();
        await Register(subject, Claims(), Base);
        var etag = (await SendPerson<PersonModel>(HttpMethod.Get, subject)).Message.Headers.ETag!.ToString();

        // act
        var response = await SendPerson<ValidationProblemDetails>(HttpMethod.Put, subject, body: new UpdatePerson { DisplayName = "Never", Locale = "xx-XX", TimeZone = "Europe/Nowhere" }, etag: etag);

        // assert
        response.StatusCode.Should().Be(HttpStatusCode.BadRequest);
        response.Content!.Errors.Keys.Should().BeEquivalentTo(nameof(UpdatePerson.Locale), nameof(UpdatePerson.TimeZone));
    }

    [Fact]
    public async Task UpdatePerson_OldTimeZoneNameFromToken_RegisteredAndOtherValuesCanBeSaved() // Asia/Calcutta is the old name of Asia/Kolkata, and not in the list
    {
        // arrange
        var subject = NewSubject();
        var claims = new Dictionary<string, object> { ["zoneinfo"] = "Asia/Calcutta" };
        await Register(subject, claims, Base);
        var etag = (await SendPerson<PersonModel>(HttpMethod.Get, subject, claims: claims)).Message.Headers.ETag!.ToString();

        // act
        var response = await SendPerson<PersonModel>(HttpMethod.Put, subject, body: new UpdatePerson { DisplayName = "Changed", TimeZone = "Asia/Calcutta" }, etag: etag, claims: claims);

        // assert
        response.StatusCode.Should().Be(HttpStatusCode.OK);
        (response.Content!.DisplayName, response.Content.TimeZone, response.Content.TimeZoneSource).Should().Be(("Changed", "Asia/Calcutta", ValueSource.IdentityProvider));
    }

    [Fact]
    public async Task Get_LocaleAndTimeZoneFromTokenThenReleasedChangedAndCleared_CurrentValuesInMe()
    {
        // arrange
        var subject = NewSubject();
        await Register(subject, new Dictionary<string, object> { ["locale"] = "en-GB", ["zoneinfo"] = "Europe/London" }, Base);
        var fromToken = await GetMe(subject, new Dictionary<string, object> { ["locale"] = "en-GB", ["zoneinfo"] = "Europe/London" });

        // act
        var released = await SendPerson<PersonModel>(HttpMethod.Get, subject, claims: Claims(), issuedAt: Base.AddSeconds(10)); // a newer token without the values makes them the user's own
        var changed = await SendPerson<PersonModel>(HttpMethod.Put, subject, body: new UpdatePerson { DisplayName = "Changed", Locale = "nl-NL", TimeZone = "Europe/Amsterdam" }, etag: released.Message.Headers.ETag!.ToString());
        var afterChange = await GetMe(subject, null);
        await SendPerson<PersonModel>(HttpMethod.Put, subject, body: new UpdatePerson { DisplayName = "Changed" }, etag: changed.Message.Headers.ETag!.ToString());
        var afterClearing = await GetMe(subject, null);

        // assert
        (fromToken.Locale, fromToken.TimeZone).Should().Be(("en-GB", "Europe/London"));
        (afterChange.Locale, afterChange.TimeZone).Should().Be(("nl-NL", "Europe/Amsterdam"));
        (afterClearing.Locale, afterClearing.TimeZone).Should().Be((null, null));
    }

    [Fact]
    public async Task UpdatePerson_BodyWithSourceAndOtherPersonId_ValueStoredAsUsersAndOtherPersonUnchanged()
    {
        // arrange
        var subject = NewSubject();
        var registered = await Register(subject, Claims(), Base);
        var etag = (await SendPerson<PersonModel>(HttpMethod.Get, subject)).Message.Headers.ETag!.ToString();
        var otherBefore = await GetPerson(TestUsers.User01Active.PersonId);
        var body = new { displayName = "Mass", displayNameSource = "IdentityProvider", id = TestUsers.User01Active.PersonId, userId = TestUsers.User01Active.Id };

        // act
        var response = await SendPerson<PersonModel>(HttpMethod.Put, subject, body: body, etag: etag);

        // assert
        response.StatusCode.Should().Be(HttpStatusCode.OK);
        response.Content!.Id.Should().Be(registered.PersonId);
        response.Content.DisplayNameSource.Should().Be(ValueSource.User);
        (await GetPerson(registered.PersonId)).DisplayNameSource.Should().Be(ValueSource.User);
        (await GetPerson(TestUsers.User01Active.PersonId)).Version.Should().Be(otherBefore.Version);
    }

    [Fact]
    public async Task UpdatePerson_IfMatchMissingOrStale_Status428And412()
    {
        // arrange
        var subject = NewSubject();
        await Register(subject, Claims(), Base);
        var etag = (await SendPerson<PersonModel>(HttpMethod.Get, subject)).Message.Headers.ETag!.ToString();
        (await SendPerson<PersonModel>(HttpMethod.Put, subject, body: new UpdatePerson { DisplayName = "First" }, etag: etag)).StatusCode.Should().Be(HttpStatusCode.OK);

        // act
        var missing = await SendPerson<ProblemDetails>(HttpMethod.Put, subject, body: new UpdatePerson { DisplayName = "Second" });
        var stale = await SendPerson<ProblemDetails>(HttpMethod.Put, subject, body: new UpdatePerson { DisplayName = "Second" }, etag: etag);

        // assert
        missing.StatusCode.Should().Be(HttpStatusCode.PreconditionRequired);
        stale.StatusCode.Should().Be(HttpStatusCode.PreconditionFailed);
    }

    [Theory]
    [InlineData("{\"givenName\":\"Never\"}", null)] // the framework reports it for the body ("$"), not for the property
    [InlineData("{\"givenName\":\"Never\",\"displayName\":null}", nameof(UpdatePerson.DisplayName))]
    [InlineData("{\"givenName\":\"Never\",\"displayName\":\"\"}", nameof(UpdatePerson.DisplayName))]
    [InlineData("{\"givenName\":\"Never\",\"displayName\":\"  \"}", nameof(UpdatePerson.DisplayName))]
    public async Task UpdatePerson_DisplayNameMissing_Status400AndPersonUnchanged(string json, string? expectedKey)
    {
        // arrange
        var subject = NewSubject();
        await Register(subject, Claims(), Base);
        var before = await SendPerson<PersonModel>(HttpMethod.Get, subject);

        // act
        var response = await SendPerson<ValidationProblemDetails>(HttpMethod.Put, subject, body: JsonNode.Parse(json), etag: before.Message.Headers.ETag!.ToString());

        // assert
        response.StatusCode.Should().Be(HttpStatusCode.BadRequest);
        if (expectedKey != null) response.Content!.Errors.Should().ContainKey(expectedKey);
        var after = await SendPerson<PersonModel>(HttpMethod.Get, subject);
        after.Content.Should().BeEquivalentTo(before.Content);
        after.Message.Headers.ETag.Should().Be(before.Message.Headers.ETag);
    }

    [Fact]
    public async Task UpdatePerson_ValueFromIdentityProvider_OtherValueStatus400AndReleasedValueCanBeChanged()
    {
        // arrange
        var subject = NewSubject();
        var claims = Claims(name: "Provider Name");
        await Register(subject, claims, Base);
        var etag = (await SendPerson<PersonModel>(HttpMethod.Get, subject, claims: claims)).Message.Headers.ETag!.ToString();

        // act
        var different = await SendPerson<ValidationProblemDetails>(HttpMethod.Put, subject, body: new UpdatePerson { DisplayName = "Other Name" }, etag: etag, claims: claims);
        var releasedWithOldETag = await SendPerson<ProblemDetails>(HttpMethod.Put, subject, body: new UpdatePerson { DisplayName = "Other Name" }, etag: etag, claims: Claims(email: "released@example.com"), issuedAt: Base.AddSeconds(10)); // a newer token without the name releases it, which changes the version
        var releasedETag = (await SendPerson<PersonModel>(HttpMethod.Get, subject, claims: Claims(email: "released@example.com"), issuedAt: Base.AddSeconds(10))).Message.Headers.ETag!.ToString();
        var released = await SendPerson<PersonModel>(HttpMethod.Put, subject, body: new UpdatePerson { DisplayName = "Other Name" }, etag: releasedETag, claims: Claims(email: "released@example.com"), issuedAt: Base.AddSeconds(10));

        // assert
        different.StatusCode.Should().Be(HttpStatusCode.BadRequest);
        different.Content!.Errors.Should().ContainKey(nameof(UpdatePerson.DisplayName)).WhoseValue.Should().ContainSingle().Which.Should().Contain("identity provider");
        releasedWithOldETag.StatusCode.Should().Be(HttpStatusCode.PreconditionFailed);
        released.StatusCode.Should().Be(HttpStatusCode.OK);
        released.Content!.DisplayName.Should().Be("Other Name");
        released.Content.DisplayNameSource.Should().Be(ValueSource.User);
    }

    [Fact]
    public async Task UpdateContactDetails_NewlyRegisteredUser_Status200AndSentValuesStoredAsUnverifiedRowsOfTheUser()
    {
        // arrange
        var subject = NewSubject();
        var registered = await Register(subject, Claims(), Base);
        var etag = (await SendPerson<PersonModel>(HttpMethod.Get, subject)).Message.Headers.ETag!.ToString();
        var otherRow = (await GetEmailAddresses(TestUsers.User01Active.PersonId)).Single();
        var body = new
        {
            emailAddresses = new[] { new { address = "x@y.test", isPrimary = true, isVerified = true, source = "IdentityProvider", id = otherRow.Id } },
            phoneNumbers = new[] { new { number = "+15550100001", isPrimary = true, isVerified = true } },
        };

        // act
        var response = await SendPerson<PersonModel>(HttpMethod.Put, subject, "/contact-details", body, etag);

        // assert
        response.StatusCode.Should().Be(HttpStatusCode.OK);
        response.Content!.Id.Should().Be(registered.PersonId);
        var email = response.Content.EmailAddresses.Should().ContainSingle().Which;
        (email.Address, email.IsVerified, email.Source).Should().Be(("x@y.test", false, ValueSource.User));
        email.Id.Should().NotBe(otherRow.Id);
        response.Content.PhoneNumbers.Should().ContainSingle().Which.IsVerified.Should().BeFalse();
        response.Message.Headers.ETag!.ToString().Should().NotBe(etag);
        (await GetEmailAddresses(TestUsers.User01Active.PersonId)).Single().Should().BeEquivalentTo(otherRow);
    }

    [Fact]
    public async Task UpdateContactDetails_IfMatchMissingOrStale_Status428And412()
    {
        // arrange
        var subject = NewSubject();
        await Register(subject, Claims(), Base);
        var etag = (await SendPerson<PersonModel>(HttpMethod.Get, subject)).Message.Headers.ETag!.ToString();
        var body = new UpdateContactDetails { EmailAddresses = [new UpdateEmailAddress { Address = "a@x.test", IsPrimary = true }], PhoneNumbers = [] };
        (await SendPerson<PersonModel>(HttpMethod.Put, subject, "/contact-details", body, etag)).StatusCode.Should().Be(HttpStatusCode.OK);

        // act
        var missing = await SendPerson<ProblemDetails>(HttpMethod.Put, subject, "/contact-details", body);
        var stale = await SendPerson<ProblemDetails>(HttpMethod.Put, subject, "/contact-details", body, etag);

        // assert
        missing.StatusCode.Should().Be(HttpStatusCode.PreconditionRequired);
        stale.StatusCode.Should().Be(HttpStatusCode.PreconditionFailed);
    }

    [Fact]
    public async Task UpdateContactDetails_RowOfIdentityProviderRemoved_Status400KeyedByList()
    {
        // arrange
        var subject = NewSubject();
        var claims = Claims(email: "provider@example.com", emailVerified: true);
        await Register(subject, claims, Base);
        var etag = (await SendPerson<PersonModel>(HttpMethod.Get, subject, claims: claims)).Message.Headers.ETag!.ToString();
        var body = new UpdateContactDetails { EmailAddresses = [new UpdateEmailAddress { Address = "other@example.com", IsPrimary = true }], PhoneNumbers = [] };

        // act
        var response = await SendPerson<ValidationProblemDetails>(HttpMethod.Put, subject, "/contact-details", body, etag, claims);

        // assert
        response.StatusCode.Should().Be(HttpStatusCode.BadRequest);
        response.Content!.Errors.Keys.Should().Equal(nameof(UpdateContactDetails.EmailAddresses));
    }

    // a missing or null list is a validation error, not an exception
    [Theory]
    [InlineData("{\"emailAddresses\":null,\"phoneNumbers\":[]}")]
    [InlineData("{\"phoneNumbers\":[]}")]
    [InlineData("{\"emailAddresses\":[],\"phoneNumbers\":null}")]
    [InlineData("{}")]
    public async Task UpdateContactDetails_ListNullOrMissing_Status400(string json)
    {
        // arrange
        var subject = NewSubject();
        await Register(subject, Claims(), Base);
        var etag = (await SendPerson<PersonModel>(HttpMethod.Get, subject)).Message.Headers.ETag!.ToString();
        var request = new FluentHttpRequest(HttpMethod.Put, RequestUri + "/person/contact-details").SetAuthorizationHeader("Bearer", TestTokens.Create(subject: subject)).AddHeader(Headers.Keys.IfMatch, etag);
        request.HttpRequestMessage.Content = new StringContent(json, System.Text.Encoding.UTF8, "application/json");

        // act
        var response = await HttpClient.SendAsyncAndReadResponseAsString(request: request, output: Output);

        // assert
        response.StatusCode.Should().Be(HttpStatusCode.BadRequest);
    }

    private async Task<ObjectHttpResponse<T>> SendPerson<T>(HttpMethod method, string subject, string path = "", object? body = null, string? etag = null, IReadOnlyDictionary<string, object>? claims = null, DateTime? issuedAt = null)
    {
        var request = new FluentHttpRequest(method, RequestUri + "/person" + path).SetAuthorizationHeader("Bearer", TestTokens.Create(subject: subject, claims: claims, issuedAt: issuedAt ?? (claims == null ? null : Base)));
        if (body != null) request.SetJsonContent(body);
        if (etag != null) request.AddHeader(Headers.Keys.IfMatch, etag);
        return await HttpClient.SendAsyncAndReadResponseAsJson<T>(request: request, output: Output);
    }

    private async Task<CurrentUserModel> GetMe(string subject, IReadOnlyDictionary<string, object>? claims)
    {
        var request = new FluentHttpRequest(HttpMethod.Get, RequestUri).SetAuthorizationHeader("Bearer", TestTokens.Create(subject: subject, claims: claims, issuedAt: claims == null ? null : Base));
        var response = await HttpClient.SendAsyncAndReadResponseAsJson<CurrentUserModel>(request: request, output: Output);
        response.StatusCode.Should().Be(HttpStatusCode.OK);
        return response.Content!;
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
        return await scope.ServiceProvider.GetRequiredService<ApplicationDbContext>().People.WhereNotDeleted().SingleAsync(x => x.Id == id, TestContext.Current.CancellationToken);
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
        return await scope.ServiceProvider.GetRequiredService<ApplicationDbContext>().EmailAddresses.IncludingDeletedUnchecked().Where(x => x.PersonId == personId).ToListAsync(TestContext.Current.CancellationToken);
    }

    private List<FakeLogRecord> SyncLogRecords() => [.. Services.GetFakeLogCollector().GetSnapshot().Where(x => x.Category == typeof(SyncPersonFromLoginRequestHandler).FullName)];

    private void AssertNoSyncError()
        => Services.GetFakeLogCollector().GetSnapshot().Should().NotContain(x => x.Level >= LogLevel.Error && x.Category == typeof(RegisteredUserAuthorizationHandler).FullName);

    // unlike other requests of a registered login, this one never saves the claims
    private Task<ObjectHttpResponse<SuggestUsernameResult>> SuggestUsername(string subject, IReadOnlyDictionary<string, object> claims)
        => HttpClient.SendAsyncAndReadResponseAsJson<SuggestUsernameResult>(request: new FluentHttpRequest(HttpMethod.Get, SuggestionUri).SetAuthorizationHeader("Bearer", TestTokens.Create(subject: subject, claims: claims)), output: Output);

    // every other test that sends profile claims registers its own subject: the seeded logins and the other tests' logins must not get profile values
    private static string NewSubject() => $"profile-{Guid.CreateVersion7()}";

    private static FluentHttpRequest NewRequest(string subject, string username, IReadOnlyDictionary<string, object>? claims = null)
        => new FluentHttpRequest(HttpMethod.Post, RequestUri).SetJsonContent(new RegisterUser { Username = username }).SetAuthorizationHeader("Bearer", TestTokens.Create(subject: subject, claims: claims));
}
