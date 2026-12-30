using Microsoft.AspNetCore.Mvc.Controllers;
using Microsoft.AspNetCore.OpenApi;
using Microsoft.OpenApi;
using System.ComponentModel;
using System.Reflection;

namespace Desic.Api.Common;

// sets the title, the general text (what all operations have in common), and the text of each tag, which is the Description of its controller
// (ASP.NET Core uses neither that nor the /// of a controller, see https://github.com/dotnet/aspnetcore/issues/64345)
internal sealed class OpenApiGeneralInformation : IOpenApiDocumentTransformer
{
    // for people who don't know this code; docs/users-and-permissions.md (Users) also has the problem types of a 403, so change both
    private const string Description = $$"""
        ## Signing in

        Send an access token of the identity provider with every request: `Authorization: Bearer <token>`.

        A new user first registers with `POST /v1/me`. Until then, the only other operation that you can use is `GET /v1/me/username-suggestion`, which suggests a username. The answer of all others is a 403. While the system is down, these two don't work either: their answer is then a 503. A new user has no permissions. Someone who is allowed to manage access can give them. `GET /v1/me/access` shows your own roles and permissions.

        ## Errors

        Every error of an operation is a problem document ([RFC 9457](https://www.rfc-editor.org/rfc/rfc9457)) with the content type `application/problem+json`. `detail`, if it is there, explains the error to a person. Its text can change, so don't let a program depend on it. Use the status code, and for these errors also `type`:

        | Status | `type` | Meaning |
        |---|---|---|
        | 403 | `{{ProblemTypes.UserNotRegistered}}` | You are signed in, but not registered yet. Use `POST /v1/me`. |
        | 403 | `{{ProblemTypes.UserNotActive}}` | Your user is disabled or deleted. |
        | 403 | `{{ProblemTypes.PermissionRequired}}` | You don't have a permission that is needed, or only an administrator can do this. `detail` says more. |
        | 403 | `{{ProblemTypes.ReadOnly}}` | The system is read-only. Reading still works, but almost nothing can be changed. |
        | 404 | `{{ProblemTypes.EntityTypeNotFound}}` | There is no entity type with this id. |
        | 404 | `{{ProblemTypes.LabelNotFound}}` | There is no label with this id. |
        | 404 | `{{ProblemTypes.PermissionNotFound}}` | There is no permission with this key. |
        | 404 | `{{ProblemTypes.PersonNotFound}}` | The person wasn't found, e.g. because it is deleted. |
        | 404 | `{{ProblemTypes.ProcessNotFound}}` | There is no process with this id. |
        | 404 | `{{ProblemTypes.RoleNotFound}}` | The role wasn't found, e.g. because it is deleted. |
        | 404 | `{{ProblemTypes.UserNotFound}}` | The user wasn't found, e.g. because it is deleted. |
        | 409 | `{{ProblemTypes.AlreadyRegistered}}` | Your login is already registered. |
        | 409 | `{{ProblemTypes.ChangedConcurrently}}` | Another request changed the same thing at the same moment. You can try again. |
        | 409 | `{{ProblemTypes.LastAdministrator}}` | There is no other administrator who can sign in. |
        | 409 | `{{ProblemTypes.PersonHasUser}}` | The person has a user. Delete the user instead, which also deletes the person. |
        | 409 | `{{ProblemTypes.RoleInUse}}` | A user has this role. |
        | 409 | `{{ProblemTypes.RoleNameExists}}` | Another role already has this name. |
        | 409 | `{{ProblemTypes.SystemRole}}` | A system role can't be changed or deleted. |
        | 409 | `{{ProblemTypes.UsernameExists}}` | Another user already has this username, or a deleted user had it. |
        | 503 | `{{ProblemTypes.Down}}` | The system is down for maintenance. Try again later. |

        A 403 with another `type` means that the access token doesn't say who you are.

        A 400 usually has `errors`, with the messages for each value that is not valid. The names can have other capitals than in the request, e.g. `Name` for `name`. If the body can't be read, a name can also be a place in the body, e.g. `$.name`, or a name that isn't in your request. Without `errors`, `detail` says what is wrong.

        A 500 is an error in the api itself. Report it with its `traceId`.

        The api ignores query parameters and properties that it doesn't know, without an error. So check the spelling if a filter doesn't seem to work.

        ## Lists

        Most lists return at most 50 items, unless you ask for another number with `Count`. For the next page, increase `StartIndex` by the number of items that you got, until a page is empty. If the list changes while you get the pages, you can miss an item or get one twice. A list has its own order if you don't choose one with `OrderBy`.

        ## Changing an item

        The answer with an item that can be changed often has a header `ETag`, which is the version of the item. Some operations need it: send the value back in the header `If-Match`, including the quotes. If the item was changed in the meantime, the answer is a 412 and nothing is saved. This way you can't undo the change of someone else by accident.

        An answer leaves out a property that has no value.

        A `PUT` with a body replaces all values that the body can have. A value that you leave out is cleared, or is an error if it is required. So also send the ones that stay the same.

        ## Dates

        Every date with a time in an answer is in UTC, e.g. `2026-12-09T15:05:00Z`. In a query parameter you can also use another offset, e.g. `2026-12-09T15:05:00-05:00`. The offset is required. Write the `+` of a positive offset as `%2B`.

        ## Getting only what changed

        You can do this with the lists of users, people, roles, processes, labels and countries.

        1. Use `OrderBy=ModifiedOn&Asc=false`, and `ModifiedOnMin` with the moment from which you want the changes. Get all pages, and keep `ModifiedOnMin` the same for all of them.
        2. For the next time, take the newest `modified.on` that you got, and subtract a few minutes. You then get some items twice. If you didn't get all pages, or nothing at all, use the same `ModifiedOnMin` again.
        3. Use `Deleted=Include` to also get deleted items. You need an extra permission for this, and the lists of processes, labels and countries don't have it. Without deleted items, an item that is deleted while you get the pages moves the others, so you can miss one. So get the complete list now and then.
        4. Don't use other filters whose outcome can change, such as a name. Check these values in the answer instead.

        You don't see it when a user gets or loses a role or permission, or when the name of a user's person changes (the list of people does show that one). You do see it when a role gets or loses a permission.
        """;

    public Task TransformAsync(OpenApiDocument document, OpenApiDocumentTransformerContext context, CancellationToken cancellationToken)
    {
        document.Info = new OpenApiInfo { Title = "Desic API", Version = context.DocumentName, Description = Description };
        document.Servers?.Clear(); // the address that the document was requested from means nothing in a stored file

        var descriptions = context.DescriptionGroups.SelectMany(x => x.Items)
            .Select(x => x.ActionDescriptor)
            .OfType<ControllerActionDescriptor>()
            .DistinctBy(x => x.ControllerName)
            .ToDictionary(x => x.ControllerName, x => x.ControllerTypeInfo.GetCustomAttribute<DescriptionAttribute>()?.Description);
        foreach (var tag in document.Tags ?? new HashSet<OpenApiTag>()) tag.Description = descriptions.GetValueOrDefault(tag.Name!);
        return Task.CompletedTask;
    }
}
