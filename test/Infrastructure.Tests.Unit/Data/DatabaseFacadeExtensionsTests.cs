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

    [Theory]
    [InlineData("Microsoft.EntityFrameworkCore.Sqlite", "")]
    [InlineData("Microsoft.EntityFrameworkCore.SqlServer", " WITH (HOLDLOCK)")]
    public void LockUntilTransactionEndsHint_KnownProvider_ItsHint(string providerName, string expected)
        => Database(providerName).LockUntilTransactionEndsHint().Should().Be(expected);

    [Theory]
    [InlineData("Microsoft.EntityFrameworkCore.InMemory")]
    [InlineData("Npgsql.EntityFrameworkCore.PostgreSQL")]
    [InlineData(null)]
    public void LockUntilTransactionEndsHint_UnknownProvider_Throws(string? providerName) // without a lock something could be saved after the system became read-only
    {
        var act = () => Database(providerName).LockUntilTransactionEndsHint();
        act.Should().Throw<NotSupportedException>();
    }

    [Theory]
    [InlineData("Microsoft.EntityFrameworkCore.InMemory")]
    [InlineData("Npgsql.EntityFrameworkCore.PostgreSQL")]
    [InlineData(null)]
    public async Task BeginSeedingTransactionAsync_UnknownProvider_Throws(string? providerName) // without a lock two seedings at once could add everything twice
    {
        var act = () => Database(providerName).BeginSeedingTransactionAsync(TestContext.Current.CancellationToken);
        await act.Should().ThrowAsync<NotSupportedException>();
    }

    [Theory]
    [InlineData("Microsoft.EntityFrameworkCore.InMemory")]
    [InlineData("Npgsql.EntityFrameworkCore.PostgreSQL")]
    [InlineData(null)]
    public async Task BeginExclusiveTransactionAsync_UnknownProvider_Throws(string? providerName) // without a lock two changes at once could both be saved
    {
        var act = () => Database(providerName).BeginExclusiveTransactionAsync("name", TestContext.Current.CancellationToken);
        await act.Should().ThrowAsync<NotSupportedException>();
    }

    private static DatabaseFacade Database(string? providerName)
    {
        var mock = new Mock<DatabaseFacade>(new DbContext(new DbContextOptions<DbContext>()));
        mock.Setup(x => x.ProviderName).Returns(providerName);
        return mock.Object;
    }
}
