using AwesomeAssertions;
using Desic.Infrastructure.Data;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Moq;

namespace Desic.Infrastructure.Tests.Unit.Data;

public class DatabaseFacadeExtensionsTests
{
    [Theory]
    [InlineData("Microsoft.EntityFrameworkCore.InMemory", null)]
    [InlineData("Microsoft.EntityFrameworkCore.Sqlite", "NOCASE")]
    [InlineData("Microsoft.EntityFrameworkCore.SqlServer", "Latin1_General_100_CI_AS_KS_WS_SC")]
    public void CaseInsensitiveCollation_KnownProvider_ItsCollation(string providerName, string? expected)
        => Database(providerName).CaseInsensitiveCollation().Should().Be(expected);

    [Theory]
    [InlineData("Npgsql.EntityFrameworkCore.PostgreSQL")]
    [InlineData(null)]
    public void CaseInsensitiveCollation_UnknownProvider_Throws(string? providerName) // its default could allow usernames that only differ in capitals
    {
        var act = () => Database(providerName).CaseInsensitiveCollation();
        act.Should().Throw<NotSupportedException>();
    }

    private static DatabaseFacade Database(string? providerName)
    {
        var mock = new Mock<DatabaseFacade>(new DbContext(new DbContextOptions<DbContext>()));
        mock.Setup(x => x.ProviderName).Returns(providerName);
        return mock.Object;
    }
}
