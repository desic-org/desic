using Desic.Application.Users.Current;

namespace Desic.Application.Tests.Integration;

public static class TestCallers
{
    // for requests that need a caller, but not a permission
    public static CurrentUser Nobody { get; } = new(Id: Guid.Empty, Username: "nobody", Permissions: new HashSet<string>());
}
