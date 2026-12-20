using AwesomeAssertions;
using Desic.Application.Users;
using Desic.Shared.Extensions;

namespace Desic.Application.Tests.Unit.Common.Models;

public class CommonFilterTests
{
    [Fact]
    public void ToString_CommonFiltersSet_ContainsTheirValues() // for the log, where the generated ToString only has the type of a list
        => new UsersFilter { Id = [1.ToGuid(), 2.ToGuid()], IsActive = true }.ToString()
            .Should().Be($"UsersFilter {{ Id = [{1.ToGuid()}, {2.ToGuid()}], IsActive = True, Username = , UsernameContains =  }}");

    [Fact]
    public void ToString_NothingSet_NoValues()
        => new UsersFilter().ToString().Should().Be("UsersFilter { Id = , IsActive = , Username = , UsernameContains =  }");
}
