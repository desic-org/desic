using AwesomeAssertions;
using Desic.Application.People;
using Desic.Application.People.List;

namespace Desic.Application.Tests.Unit.People;

public class PeopleFilterTests
{
    [Fact]
    public void ToString_NameContainsSet_DoesNotContainTheSearchedText()
    {
        var filter = new PeopleFilter { Id = [Guid.CreateVersion7()], HasUser = true, NameContains = "Secret Name" };

        filter.ToString().Should().NotContain("Secret Name").And.Contain("NameContains = set").And.Contain($"Id = [{filter.Id.Single()}]").And.Contain("HasUser = True");
        new ListPeopleRequest { CurrentUser = TestCallers.Nobody, Filter = filter }.ToString().Should().NotContain("Secret Name"); // as logged by the logging behavior
    }

    [Fact]
    public void ToString_NameContainsNotSet_SaysSoAndPrintsIdAndHasUser()
        => new PeopleFilter().ToString().Should().Contain("NameContains = not set").And.Contain("HasUser = ");
}
