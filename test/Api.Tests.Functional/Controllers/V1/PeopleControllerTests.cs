using AwesomeAssertions;
using Desic.Api.Common;
using Desic.Application.People;
using Desic.Application.People.Create;
using Desic.Application.People.List;
using Desic.Application.People.Update;
using Desic.Application.People.UpdateContactDetails;
using Desic.Application.Users;
using Desic.Application.Users.Register;
using Desic.Domain.Authorization;
using Desic.Domain.People;
using Desic.Domain.UserPermissions;
using Desic.Infrastructure.Data;
using Desic.Infrastructure.Data.TestData.People;
using Desic.Infrastructure.Data.TestData.Users;
using Desic.Testing.Integration.Db;
using Desic.Testing.Integration.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.DependencyInjection;
using System.Net;
using System.Text.Json.Nodes;

namespace Desic.Api.Tests.Functional.Controllers.V1;

public class PeopleControllerTests(SeededAppDatabase testDatabase, ITestOutputHelper output) : TestWebAppDependencyTests(testDatabase, output), IClassFixture<SeededAppDatabase>
{
    private const string RequestUri = "/v1/people";

    [Fact]
    public async Task List_FilteredAndOrderedByTwoProperties_Status200WithExpectedPage()
    {
        // arrange
        var request = new FluentHttpRequest(HttpMethod.Get, $"{RequestUri}?nameContains=Predefined&orderBy=FamilyName&asc=false&startIndex=1&count=2&includeTotalCount=true");

        // act
        var response = await HttpClient.SendAsyncAndReadResponseAsJson<ListPeopleResult>(request: request, output: Output);

        // assert
        response.StatusCode.Should().Be(HttpStatusCode.OK);
        response.Content.Should().NotBeNull();
        response.Content.TotalCount.Should().Be(4); // without the soft deleted person
        response.Content.Items.Select(x => x.FamilyName).Should().Equal("User 4", "User 2"); // "User 5" is on the previous page
        response.Content.Items.First().Should().BeEquivalentTo(new PersonView { Id = TestUsers.User04Active.PersonId, CreatedOn = TestUsers.User04Active.CreatedOn, DisplayName = "Predefined User 4", GivenName = "Predefined", FamilyName = "User 4", UserId = TestUsers.User04Active.Id });
    }

    [Fact]
    public async Task List_PersonWithoutUser_JsonHasNoUserId()
    {
        // act
        var response = await HttpClient.SendAsyncAndReadResponseAsString(request: new FluentHttpRequest(HttpMethod.Get, $"{RequestUri}?hasUser=false&nameContains=Contact&count=1"), output: Output);

        // assert
        response.StatusCode.Should().Be(HttpStatusCode.OK);
        response.Content.Should().Contain("\"displayName\":\"Contact Person 1000000001\"").And.NotContainAny("userId", "emailAddresses", "phoneNumbers");
    }

    [Fact]
    public async Task List_NameContainsOf200Characters_Status200()
        => (await HttpClient.SendAsyncAndReadResponseAsString(request: new FluentHttpRequest(HttpMethod.Get, $"{RequestUri}?nameContains={new string('a', 200)}"), output: Output)).StatusCode.Should().Be(HttpStatusCode.OK);

    [Theory]
    [InlineData("orderBy=DisplayName&asc=true&asc=false")] // more directions than properties
    [InlineData("orderBy=FamilyName&orderBy=FamilyName")]
    [InlineData("orderBy=Version")] // not supported
    [InlineData("hasUser=maybe")]
    public async Task List_InvalidRequest_Status400(string query)
        => (await HttpClient.SendAsyncAndReadResponseAsString(request: new FluentHttpRequest(HttpMethod.Get, $"{RequestUri}?{query}"), output: Output)).StatusCode.Should().Be(HttpStatusCode.BadRequest);

    [Fact]
    public async Task List_NameContainsOf201Characters_Status400()
        => (await HttpClient.SendAsyncAndReadResponseAsString(request: new FluentHttpRequest(HttpMethod.Get, $"{RequestUri}?nameContains={new string('a', 201)}"), output: Output)).StatusCode.Should().Be(HttpStatusCode.BadRequest);

    [Fact]
    public async Task Get_PersonExists_Status200WithPersonContactDetailsAndETag()
    {
        // arrange
        var user = TestUsers.User01Active;
        var request = new FluentHttpRequest(HttpMethod.Get, $"{RequestUri}/{user.PersonId}");

        // act
        var response = await HttpClient.SendAsyncAndReadResponseAsJson<PersonModel>(request: request, output: Output);

        // assert
        response.StatusCode.Should().Be(HttpStatusCode.OK);
        response.Message.Headers.ETag.Should().NotBeNull();
        response.Content.Should().NotBeNull();
        response.Content.Id.Should().Be(user.PersonId);
        response.Content.UserId.Should().Be(user.Id);
        response.Content.DisplayName.Should().Be("Predefined User 1");
        response.Content.EmailAddresses.Should().ContainSingle().Which.Address.Should().Be("predefined-1@desic.test");
        response.Content.PhoneNumbers.Should().ContainSingle().Which.Number.Should().Be("+15550100001");
        response.Content.DisplayNameSource.Should().Be(ValueSource.User);
    }

    [Fact]
    public async Task Get_SourceOfValues_JsonHasTheNames()
    {
        var response = await HttpClient.SendAsyncAndReadResponseAsString(request: new FluentHttpRequest(HttpMethod.Get, $"{RequestUri}/{TestUsers.User01Active.PersonId}"), output: Output);

        response.Content.Should().Contain("\"displayNameSource\":\"User\"").And.Contain("\"source\":\"User\"");
    }

    // the administrator has every permission, so a user with only the one permission is needed to see the difference
    [Fact]
    public async Task Get_CallerWithOnlyReadPermission_JsonWithoutContactDetails()
    {
        // arrange
        var subject = "people-read-only";
        await RegisterWithPermissions(subject, Permissions.People.Read);

        // act
        var response = await HttpClient.SendAsyncAndReadResponseAsString(request: AsSubject(new FluentHttpRequest(HttpMethod.Get, $"{RequestUri}/{TestUsers.User01Active.PersonId}"), subject), output: Output);

        // assert
        response.StatusCode.Should().Be(HttpStatusCode.OK);
        response.Content.Should().Contain("\"displayName\":\"Predefined User 1\"").And.NotContainAny("emailAddresses", "phoneNumbers", "predefined-1@desic.test", "15550100001");
    }

    [Fact]
    public async Task Get_CallerWithContactDetailsPermission_JsonWithContactDetails()
    {
        // arrange
        var subject = "people-read-contact-details";
        await RegisterWithPermissions(subject, Permissions.People.Read, Permissions.People.ReadContactDetails);

        // act
        var response = await HttpClient.SendAsyncAndReadResponseAsString(request: AsSubject(new FluentHttpRequest(HttpMethod.Get, $"{RequestUri}/{TestUsers.User01Active.PersonId}"), subject), output: Output);

        // assert
        response.Content.Should().Contain("\"emailAddresses\"").And.Contain("predefined-1@desic.test").And.Contain("\"phoneNumbers\"");
    }

    [Fact]
    public async Task Get_OwnPersonWithoutAnyPermission_Status403AtTheEndpoint()
    {
        // arrange
        var subject = "people-own-no-permissions";
        var user = await Register(subject);

        // act
        var response = await HttpClient.SendAsyncAndReadResponseAsJson<ProblemDetails>(request: AsSubject(new FluentHttpRequest(HttpMethod.Get, $"{RequestUri}/{user.PersonId}"), subject), output: Output);

        // assert
        response.StatusCode.Should().Be(HttpStatusCode.Forbidden);
    }

    [Fact]
    public async Task Get_PersonDoesNotExist_Status404NotFound()
    {
        var response = await HttpClient.SendAsyncAndReadResponseAsJson<ProblemDetails>(request: new FluentHttpRequest(HttpMethod.Get, $"{RequestUri}/a0000000-0000-0000-0000-000000000001"), output: Output); // does not exist in seeded data

        response.StatusCode.Should().Be(HttpStatusCode.NotFound);
        response.Content.Should().NotBeNull();
        response.Content.Status.Should().Be(404);
    }

    [Fact]
    public async Task Get_PersonSoftDeleted_Status404NotFound()
        => (await HttpClient.SendAsyncAndReadResponseAsJson<ProblemDetails>(request: new FluentHttpRequest(HttpMethod.Get, $"{RequestUri}/{TestUsers.User03DeletedInactive.PersonId}"), output: Output)).StatusCode.Should().Be(HttpStatusCode.NotFound); // exists (soft deleted) in seeded data

    [Fact]
    public async Task Get_ContactWithoutUser_Status200WithoutUserId()
    {
        var response = await HttpClient.SendAsyncAndReadResponseAsString(request: new FluentHttpRequest(HttpMethod.Get, $"{RequestUri}/{TestPeople.GetId(TestPeople.FirstContactSequentialId)}"), output: Output);

        response.StatusCode.Should().Be(HttpStatusCode.OK);
        response.Content.Should().NotContain("userId");
    }

    [Fact]
    public async Task Create_ValidRequestNoPreferHeader_Status201WithRelativeLocationAndHeadersAndNoContent()
    {
        // act
        var response = await HttpClient.SendAsyncAndReadResponseAsString(request: new FluentHttpRequest(HttpMethod.Post, RequestUri).SetJsonContent(new CreatePerson { DisplayName = "Created Contact" }), output: Output);

        // assert
        response.StatusCode.Should().Be(HttpStatusCode.Created);
        var id = Guid.Parse(response.Message.Headers.GetValues(Headers.Keys.EntityId).Single());
        response.Message.Headers.Location!.OriginalString.Should().Be($"{RequestUri}/{id}");
        response.Message.Headers.ETag.Should().NotBeNull();
        response.Content.Should().BeNullOrEmpty();
        var created = await Get(id);
        created.Content!.DisplayName.Should().Be("Created Contact");
        created.Message.Headers.ETag.Should().Be(response.Message.Headers.ETag);
    }

    // the members are named as in PersonModel's json; the request model has no such members, so they are ignored
    [Fact]
    public async Task Create_BodyWithSourceAndUserId_PersonWithSourceUserAndWithoutUser()
    {
        // arrange
        var body = new { displayName = "Mass Assigned", displayNameSource = "IdentityProvider", userId = TestUsers.User01Active.Id, id = TestUsers.User01Active.PersonId };

        // act
        var response = await HttpClient.SendAsyncAndReadResponseAsJson<PersonModel>(request: new FluentHttpRequest(HttpMethod.Post, RequestUri).SetJsonContent(body).AddHeader(Headers.Keys.Prefer, "return=representation"), output: Output);

        // assert
        response.StatusCode.Should().Be(HttpStatusCode.Created);
        response.Content!.DisplayName.Should().Be("Mass Assigned");
        response.Content.DisplayNameSource.Should().Be(ValueSource.User);
        response.Content.UserId.Should().BeNull();
        response.Content.Id.Should().NotBe(TestUsers.User01Active.PersonId);
        (await Get(TestUsers.User01Active.PersonId)).Content!.DisplayName.Should().Be("Predefined User 1");
    }

    [Theory]
    [InlineData(nameof(CreatePerson.DisplayName), " leading space")]
    [InlineData(nameof(CreatePerson.GivenName), "")]
    [InlineData(nameof(CreatePerson.FamilyName), "line\nbreak")]
    [InlineData(nameof(CreatePerson.Locale), "en_US")]
    [InlineData(nameof(CreatePerson.TimeZone), "Europe//Amsterdam")]
    [InlineData(nameof(CreatePerson.Locale), "xx-XX")] // a valid shape, but not in the list
    [InlineData(nameof(CreatePerson.TimeZone), "Europe/Nowhere")]
    public async Task Create_InvalidValue_Status400KeyedByProperty(string property, string value)
    {
        var body = new Dictionary<string, string> { ["displayName"] = "Valid", [char.ToLowerInvariant(property[0]) + property[1..]] = value };

        var response = await HttpClient.SendAsyncAndReadResponseAsJson<ValidationProblemDetails>(request: new FluentHttpRequest(HttpMethod.Post, RequestUri).SetJsonContent(body), output: Output);

        response.StatusCode.Should().Be(HttpStatusCode.BadRequest);
        response.Content!.Errors.Should().ContainKey(property);
    }

    [Theory]
    [InlineData("{\"givenName\":\"Not Created\"}", null)] // the framework reports it for the body ("$"), not for the property
    [InlineData("{\"givenName\":\"Not Created\",\"displayName\":null}", nameof(CreatePerson.DisplayName))]
    [InlineData("{\"givenName\":\"Not Created\",\"displayName\":\"\"}", nameof(CreatePerson.DisplayName))]
    [InlineData("{\"givenName\":\"Not Created\",\"displayName\":\"  \"}", nameof(CreatePerson.DisplayName))]
    public async Task Create_DisplayNameMissing_Status400AndNothingCreated(string json, string? expectedKey)
    {
        // act
        var response = await HttpClient.SendAsyncAndReadResponseAsJson<ValidationProblemDetails>(request: new FluentHttpRequest(HttpMethod.Post, RequestUri).SetJsonContent(JsonNode.Parse(json)!), output: Output);

        // assert
        response.StatusCode.Should().Be(HttpStatusCode.BadRequest);
        if (expectedKey != null) response.Content!.Errors.Should().ContainKey(expectedKey);
        var people = await Send<ListPeopleResult>(HttpMethod.Get, $"{RequestUri}?includeTotalCount=true&nameContains=Not%20Created");
        people.Content!.TotalCount.Should().Be(0);
    }

    [Fact]
    public async Task Update_UnknownLocaleAndTimeZone_Status400KeyedByBoth()
    {
        // arrange
        var (id, etag) = await Create("Update Unknown");

        // act
        var response = await Send<ValidationProblemDetails>(HttpMethod.Put, $"{RequestUri}/{id}", new UpdatePerson { DisplayName = "Never", Locale = "xx-XX", TimeZone = "Europe/Nowhere" }, etag);

        // assert
        response.StatusCode.Should().Be(HttpStatusCode.BadRequest);
        response.Content!.Errors.Keys.Should().BeEquivalentTo(nameof(UpdatePerson.Locale), nameof(UpdatePerson.TimeZone));
        (await Get(id)).Content!.DisplayName.Should().Be("Update Unknown");
    }

    [Fact]
    public async Task Update_ETagsFromPreviousResponses_Status200AndOutdatedETagStatus412()
    {
        // arrange
        var (id, etagCreated) = await Create("Update Valid");
        var uri = $"{RequestUri}/{id}";

        // act
        var first = await Send<PersonModel>(HttpMethod.Put, uri, new UpdatePerson { DisplayName = "Update First", Locale = "nl-NL" }, etagCreated);
        var second = await Send<PersonModel>(HttpMethod.Put, uri, new UpdatePerson { DisplayName = "Update Second" }, first.Message.Headers.ETag!.ToString());
        var outdated = await Send<ProblemDetails>(HttpMethod.Put, uri, new UpdatePerson { DisplayName = "Update Outdated" }, etagCreated);

        // assert
        first.StatusCode.Should().Be(HttpStatusCode.OK);
        first.Content!.Locale.Should().Be("nl-NL");
        second.StatusCode.Should().Be(HttpStatusCode.OK);
        second.Content!.Locale.Should().BeNull(); // a missing value is cleared
        outdated.StatusCode.Should().Be(HttpStatusCode.PreconditionFailed);
        var stored = await Get(id);
        stored.Content.Should().BeEquivalentTo(second.Content);
        stored.Message.Headers.ETag.Should().Be(second.Message.Headers.ETag);
    }

    [Theory]
    [InlineData(null, HttpStatusCode.PreconditionRequired)]
    [InlineData("*", HttpStatusCode.BadRequest)]
    [InlineData("\"not-a-version\"", HttpStatusCode.BadRequest)] // an ETag, but not one of ours
    public async Task Update_IfMatchMissingOrNotAnETag_ExpectedStatus(string? etag, HttpStatusCode expectedStatusCode)
    {
        var (id, _) = await Create("Update If-Match");

        (await Send<ProblemDetails>(HttpMethod.Put, $"{RequestUri}/{id}", new UpdatePerson { DisplayName = "Never" }, etag)).StatusCode.Should().Be(expectedStatusCode);
    }

    [Theory]
    [InlineData("{\"givenName\":\"Never\"}", null)] // the framework reports it for the body ("$"), not for the property
    [InlineData("{\"givenName\":\"Never\",\"displayName\":null}", nameof(UpdatePerson.DisplayName))]
    [InlineData("{\"givenName\":\"Never\",\"displayName\":\"\"}", nameof(UpdatePerson.DisplayName))]
    [InlineData("{\"givenName\":\"Never\",\"displayName\":\"  \"}", nameof(UpdatePerson.DisplayName))]
    public async Task Update_DisplayNameMissing_Status400AndPersonUnchanged(string json, string? expectedKey)
    {
        // arrange
        var (id, etag) = await Create("Update Without Name");
        var before = await Get(id);

        // act
        var response = await Send<ValidationProblemDetails>(HttpMethod.Put, $"{RequestUri}/{id}", JsonNode.Parse(json), etag);

        // assert
        response.StatusCode.Should().Be(HttpStatusCode.BadRequest);
        if (expectedKey != null) response.Content!.Errors.Should().ContainKey(expectedKey);
        var after = await Get(id);
        after.Content.Should().BeEquivalentTo(before.Content);
        after.Message.Headers.ETag.Should().Be(before.Message.Headers.ETag);
    }

    // the members are named as in PersonModel's json; the request model has no such members, so they are ignored
    [Fact]
    public async Task Update_BodyWithSourcesIdVersionAndUserId_Status200AndOnlyTheValuesChanged()
    {
        // arrange
        var (id, etag) = await Create("Update Mass");
        var otherId = TestUsers.User01Active.PersonId;
        var otherBefore = await Get(otherId);
        var body = new { displayName = "Update Mass New", displayNameSource = "IdentityProvider", givenNameSource = "IdentityProvider", id = otherId, version = Guid.CreateVersion7(), userId = TestUsers.User01Active.Id };

        // act
        var response = await Send<PersonModel>(HttpMethod.Put, $"{RequestUri}/{id}", body, etag);

        // assert
        response.StatusCode.Should().Be(HttpStatusCode.OK);
        response.Content!.Id.Should().Be(id);
        response.Content.DisplayName.Should().Be("Update Mass New");
        response.Content.DisplayNameSource.Should().Be(ValueSource.User);
        response.Content.GivenNameSource.Should().Be(ValueSource.User);
        response.Content.UserId.Should().BeNull();
        var list = await HttpClient.SendAsyncAndReadResponseAsString(request: new FluentHttpRequest(HttpMethod.Get, $"{RequestUri}?id={id}"), output: Output);
        list.Content.Should().Contain("Update Mass New").And.NotContain("userId");
        var otherAfter = await Get(otherId);
        otherAfter.Content.Should().BeEquivalentTo(otherBefore.Content);
        otherAfter.Message.Headers.ETag.Should().Be(otherBefore.Message.Headers.ETag);
    }

    [Fact]
    public async Task Update_ValueFromIdentityProvider_SameValueStatus200AndOtherValueStatus400KeyedByProperty()
    {
        // arrange
        const string subject = "people-provider-value";
        var registerRequest = new FluentHttpRequest(HttpMethod.Post, "/v1/me").SetJsonContent(new RegisterUser { Username = subject }).SetAuthorizationHeader("Bearer", TestTokens.Create(subject: subject, claims: new Dictionary<string, object> { ["name"] = "Provider Name" }));
        var registered = (await HttpClient.SendAsyncAndReadResponseAsJson<UserModel>(request: registerRequest, output: Output)).Content!;
        var uri = $"{RequestUri}/{registered.PersonId}";
        var current = await Get(registered.PersonId);
        current.Content!.DisplayNameSource.Should().Be(ValueSource.IdentityProvider);
        var etag = current.Message.Headers.ETag!.ToString();

        // act
        var different = await Send<ValidationProblemDetails>(HttpMethod.Put, uri, new UpdatePerson { DisplayName = "Other Name", GivenName = "Given" }, etag);
        var same = await Send<PersonModel>(HttpMethod.Put, uri, new UpdatePerson { DisplayName = "Provider Name", GivenName = "Given" }, etag);

        // assert
        different.StatusCode.Should().Be(HttpStatusCode.BadRequest);
        different.Content!.Errors.Should().ContainKey(nameof(UpdatePerson.DisplayName)).WhoseValue.Should().ContainSingle().Which.Should().Contain("identity provider");
        different.Content.Errors.Should().NotContainKey(nameof(UpdatePerson.GivenName));
        same.StatusCode.Should().Be(HttpStatusCode.OK);
        same.Content!.DisplayName.Should().Be("Provider Name");
        same.Content.DisplayNameSource.Should().Be(ValueSource.IdentityProvider);
        same.Content.GivenName.Should().Be("Given");
        same.Content.GivenNameSource.Should().Be(ValueSource.User);
    }

    // the administrator has every permission, so a caller with only people.update is needed
    [Fact]
    public async Task Update_PersonOfAdministratorByCallerWithOnlyUpdatePermission_Status403PermissionRequired()
    {
        // arrange
        const string subject = "people-update-only";
        await RegisterWithPermissions(subject, Permissions.People.Update);
        var administrator = await Get(TestUsers.User01Active.PersonId);

        // act
        var response = await Send<ProblemDetails>(HttpMethod.Put, $"{RequestUri}/{TestUsers.User01Active.PersonId}", new UpdatePerson { DisplayName = "Taken Over" }, administrator.Message.Headers.ETag!.ToString(), subject);

        // assert
        response.StatusCode.Should().Be(HttpStatusCode.Forbidden);
        response.Content!.Type.Should().Be(ProblemTypes.PermissionRequired);
        (await Get(TestUsers.User01Active.PersonId)).Content!.DisplayName.Should().Be("Predefined User 1");
    }

    [Fact]
    public async Task Update_PersonDoesNotExist_Status404()
        => (await Send<ProblemDetails>(HttpMethod.Put, $"{RequestUri}/a0000000-0000-0000-0000-000000000001", new UpdatePerson { DisplayName = "Never" }, $"\"{Guid.Empty}\"")).StatusCode.Should().Be(HttpStatusCode.NotFound);

    [Fact]
    public async Task UpdateContactDetails_ETagsFromPreviousResponses_Status200AndSameValuesAgainKeepTheETagAndOutdatedETagStatus412()
    {
        // arrange
        var (id, etagCreated) = await Create("Details Valid");
        var uri = $"{RequestUri}/{id}/contact-details";
        var details = new UpdateContactDetails
        {
            EmailAddresses = [new UpdateEmailAddress { Address = "first@x.test", IsPrimary = true }, new UpdateEmailAddress { Address = "second@x.test" }],
            PhoneNumbers = [new UpdatePhoneNumber { Number = "+15550100001", IsPrimary = true }],
        };

        // act
        var first = await Send<PersonModel>(HttpMethod.Put, uri, details, etagCreated);
        var again = await Send<PersonModel>(HttpMethod.Put, uri, details, first.Message.Headers.ETag!.ToString());
        var outdated = await Send<ProblemDetails>(HttpMethod.Put, uri, details, etagCreated);

        // assert
        first.StatusCode.Should().Be(HttpStatusCode.OK);
        first.Message.Headers.ETag.Should().NotBe(etagCreated);
        first.Content!.EmailAddresses!.Select(x => (x.Address, x.IsPrimary, x.IsVerified, x.Source)).Should().Equal(("first@x.test", true, false, ValueSource.User), ("second@x.test", false, false, ValueSource.User));
        first.Content.PhoneNumbers.Should().ContainSingle().Which.Number.Should().Be("+15550100001");
        again.StatusCode.Should().Be(HttpStatusCode.OK);
        again.Message.Headers.ETag.Should().Be(first.Message.Headers.ETag);
        outdated.StatusCode.Should().Be(HttpStatusCode.PreconditionFailed);
        var stored = await Get(id);
        stored.Content.Should().BeEquivalentTo(first.Content);
        stored.Message.Headers.ETag.Should().Be(first.Message.Headers.ETag);
    }

    [Theory]
    [InlineData(null, HttpStatusCode.PreconditionRequired)]
    [InlineData("*", HttpStatusCode.BadRequest)]
    [InlineData("\"not-a-version\"", HttpStatusCode.BadRequest)] // an ETag, but not one of ours
    public async Task UpdateContactDetails_IfMatchMissingOrNotAnETag_ExpectedStatus(string? etag, HttpStatusCode expectedStatusCode)
    {
        var (id, _) = await Create("Details If-Match");

        (await Send<ProblemDetails>(HttpMethod.Put, $"{RequestUri}/{id}/contact-details", new UpdateContactDetails { EmailAddresses = [], PhoneNumbers = [] }, etag)).StatusCode.Should().Be(expectedStatusCode);
    }

    [Fact]
    public async Task UpdateContactDetails_InvalidItems_Status400KeyedByItem()
    {
        // arrange
        var (id, etag) = await Create("Details Invalid");
        var body = new
        {
            emailAddresses = new[] { new { address = "a@x.test", isPrimary = true }, new { address = "a@b\n", isPrimary = false } },
            phoneNumbers = new[] { new { number = "+0123", isPrimary = true } },
        };

        // act
        var response = await Send<ValidationProblemDetails>(HttpMethod.Put, $"{RequestUri}/{id}/contact-details", body, etag);

        // assert
        response.StatusCode.Should().Be(HttpStatusCode.BadRequest);
        response.Content!.Errors.Keys.Should().BeEquivalentTo("EmailAddresses[1].Address", "PhoneNumbers[0].Number");
    }

    [Fact]
    public async Task UpdateContactDetails_PhoneNumberWithSpaces_Status400SaysTheFormat()
    {
        // arrange
        var (id, etag) = await Create("Details Phone Format");
        var body = new UpdateContactDetails { EmailAddresses = [], PhoneNumbers = [new UpdatePhoneNumber { Number = "+44 20 7946 0958", IsPrimary = true }] };

        // act
        var response = await Send<ValidationProblemDetails>(HttpMethod.Put, $"{RequestUri}/{id}/contact-details", body, etag);

        // assert
        response.StatusCode.Should().Be(HttpStatusCode.BadRequest);
        var error = response.Content!.Errors.Should().ContainSingle().Which;
        error.Key.Should().Be("PhoneNumbers[0].Number");
        error.Value.Should().Equal("A phone number must start with + and the country code, followed by only digits (15 at most), e.g. +442079460958");
    }

    // each failing item would add a failure, so a long list is refused as a whole
    [Fact]
    public async Task UpdateContactDetails_400000NullItems_Status400WithOnlyTheKeyOfTheList()
    {
        // arrange
        var (id, etag) = await Create("Details Long List");
        var body = new { emailAddresses = new object?[400_000], phoneNumbers = Array.Empty<object>() }; // all null

        // act
        var response = await Send<ValidationProblemDetails>(HttpMethod.Put, $"{RequestUri}/{id}/contact-details", body, etag);

        // assert
        response.StatusCode.Should().Be(HttpStatusCode.BadRequest);
        response.Content!.Errors.Keys.Should().Equal(nameof(UpdateContactDetails.EmailAddresses));
    }

    [Fact]
    public async Task UpdateContactDetails_DuplicateAndNoPrimary_Status400KeyedByList()
    {
        // arrange
        var (id, etag) = await Create("Details Lists");
        var body = new UpdateContactDetails { EmailAddresses = [new UpdateEmailAddress { Address = "a@x.test", IsPrimary = true }, new UpdateEmailAddress { Address = "A@X.test" }], PhoneNumbers = [new UpdatePhoneNumber { Number = "+15550100001" }] };

        // act
        var response = await Send<ValidationProblemDetails>(HttpMethod.Put, $"{RequestUri}/{id}/contact-details", body, etag);

        // assert
        response.StatusCode.Should().Be(HttpStatusCode.BadRequest);
        response.Content!.Errors.Keys.Should().BeEquivalentTo(nameof(UpdateContactDetails.EmailAddresses), nameof(UpdateContactDetails.PhoneNumbers));
    }

    // the members are named as in the row's json; the request model has no such members, so they are ignored
    [Fact]
    public async Task UpdateContactDetails_ItemWithSourceVerifiedAndIdOfAnotherRow_NewRowOfTheUserUnverifiedAndOtherRowUnchanged()
    {
        // arrange
        var (id, etag) = await Create("Details Mass");
        var other = await Get(TestUsers.User01Active.PersonId);
        var otherRow = other.Content!.EmailAddresses!.Single();
        var body = new
        {
            emailAddresses = new[] { new { address = "x@y.test", isPrimary = true, isVerified = true, source = "IdentityProvider", id = otherRow.Id } },
            phoneNumbers = Array.Empty<object>(),
        };

        // act
        var response = await Send<PersonModel>(HttpMethod.Put, $"{RequestUri}/{id}/contact-details", body, etag);

        // assert
        response.StatusCode.Should().Be(HttpStatusCode.OK);
        var row = response.Content!.EmailAddresses.Should().ContainSingle().Which;
        (row.Address, row.IsVerified, row.Source).Should().Be(("x@y.test", false, ValueSource.User));
        row.Id.Should().NotBe(otherRow.Id);
        var otherAfter = await Get(TestUsers.User01Active.PersonId);
        otherAfter.Content.Should().BeEquivalentTo(other.Content);
        otherAfter.Message.Headers.ETag.Should().Be(other.Message.Headers.ETag);
    }

    [Fact]
    public async Task UpdateContactDetails_RowsOfIdentityProvider_KeptWithTextAndVerifiedFlagAndRemovalStatus400KeyedByList()
    {
        // arrange
        const string subject = "people-contact-details-provider";
        var claims = new Dictionary<string, object> { ["email"] = "provider@example.com", ["email_verified"] = true, ["phone_number"] = "+15550100009", ["phone_number_verified"] = true };
        var registerRequest = new FluentHttpRequest(HttpMethod.Post, "/v1/me").SetJsonContent(new RegisterUser { Username = subject }).SetAuthorizationHeader("Bearer", TestTokens.Create(subject: subject, claims: claims));
        var registered = (await HttpClient.SendAsyncAndReadResponseAsJson<UserModel>(request: registerRequest, output: Output)).Content!;
        var uri = $"{RequestUri}/{registered.PersonId}/contact-details";
        var current = await Get(registered.PersonId);
        var providerEmail = current.Content!.EmailAddresses.Should().ContainSingle().Which;
        providerEmail.Source.Should().Be(ValueSource.IdentityProvider);
        var etag = current.Message.Headers.ETag!.ToString();

        // act
        var removed = await Send<ValidationProblemDetails>(HttpMethod.Put, uri, new UpdateContactDetails { EmailAddresses = [new UpdateEmailAddress { Address = "other@example.com", IsPrimary = true }], PhoneNumbers = [new UpdatePhoneNumber { Number = "+15550100009", IsPrimary = true }] }, etag);
        var kept = await Send<PersonModel>(HttpMethod.Put, uri, new UpdateContactDetails
        {
            EmailAddresses = [new UpdateEmailAddress { Address = "PROVIDER@example.com" }, new UpdateEmailAddress { Address = "own@example.com", IsPrimary = true }],
            PhoneNumbers = [new UpdatePhoneNumber { Number = "+15550100009", IsPrimary = true }],
        }, etag);

        // assert
        removed.StatusCode.Should().Be(HttpStatusCode.BadRequest);
        removed.Content!.Errors.Keys.Should().Equal(nameof(UpdateContactDetails.EmailAddresses));
        removed.Content.Errors[nameof(UpdateContactDetails.EmailAddresses)].Should().ContainSingle().Which.Should().Contain("identity provider");
        kept.StatusCode.Should().Be(HttpStatusCode.OK);
        var provider = kept.Content!.EmailAddresses!.Single(x => x.Source == ValueSource.IdentityProvider);
        (provider.Id, provider.Address, provider.IsVerified, provider.IsPrimary).Should().Be((providerEmail.Id, "provider@example.com", true, false)); // the primary flag is the user's to change
        kept.Content.EmailAddresses!.Single(x => x.Source == ValueSource.User).Address.Should().Be("own@example.com");
        kept.Content.PhoneNumbers.Should().ContainSingle().Which.IsVerified.Should().BeTrue();
    }

    // the administrator has every permission, so a caller with only the two permissions is needed
    [Fact]
    public async Task UpdateContactDetails_PersonOfAdministratorByCallerWithBothPermissions_Status403PermissionRequired()
    {
        // arrange
        const string subject = "people-contact-details-not-administrator";
        await RegisterWithPermissions(subject, Permissions.People.Update, Permissions.People.ReadContactDetails);
        var administrator = await Get(TestUsers.User01Active.PersonId);

        // act
        var response = await Send<ProblemDetails>(HttpMethod.Put, $"{RequestUri}/{TestUsers.User01Active.PersonId}/contact-details", new UpdateContactDetails { EmailAddresses = [], PhoneNumbers = [] }, administrator.Message.Headers.ETag!.ToString(), subject);

        // assert
        response.StatusCode.Should().Be(HttpStatusCode.Forbidden);
        response.Content!.Type.Should().Be(ProblemTypes.PermissionRequired);
        (await Get(TestUsers.User01Active.PersonId)).Content!.EmailAddresses.Should().ContainSingle().Which.Address.Should().Be("predefined-1@desic.test");
    }

    [Fact]
    public async Task UpdateContactDetails_PersonDoesNotExist_Status404()
        => (await Send<ProblemDetails>(HttpMethod.Put, $"{RequestUri}/a0000000-0000-0000-0000-000000000001/contact-details", new UpdateContactDetails { EmailAddresses = [], PhoneNumbers = [] }, $"\"{Guid.Empty}\"")).StatusCode.Should().Be(HttpStatusCode.NotFound);

    [Fact]
    public async Task Delete_Contact_Status204ThenStatus404()
    {
        // arrange
        var (id, _) = await Create("Delete Contact");
        var uri = $"{RequestUri}/{id}";

        // act and assert
        (await SendForStatus(HttpMethod.Delete, uri)).StatusCode.Should().Be(HttpStatusCode.NoContent);
        (await SendForStatus(HttpMethod.Get, uri)).StatusCode.Should().Be(HttpStatusCode.NotFound);
        (await SendForStatus(HttpMethod.Delete, uri)).StatusCode.Should().Be(HttpStatusCode.NotFound);
    }

    [Fact]
    public async Task Delete_PersonOfUser_Status409AndNothingDeleted()
    {
        // an administrator's person too: there is no administrator rule, it is always a conflict
        (await SendForStatus(HttpMethod.Delete, $"{RequestUri}/{TestUsers.User01Active.PersonId}")).StatusCode.Should().Be(HttpStatusCode.Conflict);
        (await SendForStatus(HttpMethod.Delete, $"{RequestUri}/{TestUsers.User04Active.PersonId}")).StatusCode.Should().Be(HttpStatusCode.Conflict);

        (await Get(TestUsers.User01Active.PersonId)).StatusCode.Should().Be(HttpStatusCode.OK);
    }

    private Task<StringHttpResponse> SendForStatus(HttpMethod method, string requestUri) => HttpClient.SendAsyncAndReadResponseAsString(request: new FluentHttpRequest(method, requestUri), output: Output);

    private Task<ObjectHttpResponse<PersonModel>> Get(Guid id) => Send<PersonModel>(HttpMethod.Get, $"{RequestUri}/{id}");

    private async Task<(Guid Id, string ETag)> Create(string displayName)
    {
        var response = await HttpClient.SendAsyncAndReadResponseAsString(request: new FluentHttpRequest(HttpMethod.Post, RequestUri).SetJsonContent(new CreatePerson { DisplayName = displayName, GivenName = "Given" }), output: Output);
        response.StatusCode.Should().Be(HttpStatusCode.Created);
        return (Guid.Parse(response.Message.Headers.GetValues(Headers.Keys.EntityId).Single()), response.Message.Headers.ETag!.ToString());
    }

    private Task<ObjectHttpResponse<T>> Send<T>(HttpMethod method, string requestUri, object? body = null, string? etag = null, string? subject = null)
    {
        var request = new FluentHttpRequest(method, requestUri);
        if (body != null) request.SetJsonContent(body);
        if (etag != null) request.AddHeader(Headers.Keys.IfMatch, etag);
        if (subject != null) AsSubject(request, subject);
        return HttpClient.SendAsyncAndReadResponseAsJson<T>(request: request, output: Output);
    }

    private static FluentHttpRequest AsSubject(FluentHttpRequest request, string subject) => request.SetAuthorizationHeader("Bearer", TestTokens.Create(subject: subject));

    private async Task<UserModel> Register(string subject)
    {
        var request = new FluentHttpRequest(HttpMethod.Post, "/v1/me").SetJsonContent(new RegisterUser { Username = subject }).SetAuthorizationHeader("Bearer", TestTokens.Create(subject: subject));
        var response = await HttpClient.SendAsyncAndReadResponseAsJson<UserModel>(request: request, output: Output);
        response.StatusCode.Should().Be(HttpStatusCode.Created);
        return response.Content!;
    }

    private async Task RegisterWithPermissions(string subject, params string[] permissions)
    {
        var user = await Register(subject);
        await using var scope = Services.CreateAsyncScope();
        var dbContext = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        dbContext.UserPermissions.AddRange(permissions.Select(x => new UserPermission { Id = dbContext.CreateSequentialGuid(), UserId = user.Id, Permission = x }));
        await dbContext.SaveChangesAsync(TestContext.Current.CancellationToken);
    }
}
