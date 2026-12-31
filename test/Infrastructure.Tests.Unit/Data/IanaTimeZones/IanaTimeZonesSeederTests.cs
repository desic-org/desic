using AwesomeAssertions;
using Desic.Application.Common.Infrastructure;
using Desic.Application.IanaTimeZones.List;
using Desic.Domain.Common.Extensions;
using Desic.Domain.EntityTypes;
using Desic.Domain.IanaTimeZones;
using Desic.Domain.Iso3166Countries;
using Desic.Domain.Labels;
using Desic.Infrastructure.Data;
using Desic.Infrastructure.Data.Common.Models;
using Desic.Infrastructure.Data.IanaTimeZones;
using Desic.Shared.Extensions;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;

namespace Desic.Infrastructure.Tests.Unit.Data.IanaTimeZones;

public class IanaTimeZonesSeederTests : ApplicationDbContextImSqliteDependencyTests
{
    private readonly Label _by = SystemLabels.System.ToEntity();
    private readonly SettableTimeProvider _timeProvider = new();

    private static readonly Guid _countryId1 = 1.ToGuid();
    private static readonly Guid _countryId2 = 2.ToGuid();
    private static readonly IanaTimeZoneRecord _amsterdam = new("Europe/Amsterdam", "aa", "Most areas");
    private static readonly IanaTimeZoneRecord _paris = new("Europe/Paris", "bb", null);
    private static readonly IanaTimeZoneRecord _utc = new("UTC", null, null);

    public IanaTimeZonesSeederTests()
    {
        // these need to exist due to foreign key constraints
        DbContext.EntityTypes.AddRange(SystemEntityTypes.Label.ToEntity(), SystemEntityTypes.IanaTimeZone.ToEntity(), SystemEntityTypes.Iso3166Country.ToEntity());
        DbContext.Labels.Add(_by);
        DbContext.Iso3166Countries.AddRange(NewCountry(_countryId1, isoId: 1, "aa"), NewCountry(_countryId2, isoId: 2, "bb"));
        DbContext.SaveChanges();
    }

    [Theory]
    [InlineData(SeedApplicationDatabaseMethod.Fast)]
    [InlineData(SeedApplicationDatabaseMethod.Full)]
    public async Task SeedAsync_NoExistingRecords_AllInserted(SeedApplicationDatabaseMethod method)
    {
        // act
        var result = await Seed([_amsterdam, _paris, _utc], method);

        // assert
        result.Should().BeEquivalentTo(new SeedResult { ReferenceCount = 3, Inserts = 3 });
        var timeZones = await GetAll();
        timeZones.Select(x => (x.Name, x.CountryId, x.Comments)).Should().Equal(("Europe/Amsterdam", _countryId1, "Most areas"), ("Europe/Paris", _countryId2, null), ("UTC", null, null));
        timeZones.Should().AllSatisfy(x =>
        {
            x.Id.Should().NotBeEmpty();
            x.CreatedById.Should().Be(_by.Id);
            x.CreatedOn.Should().Be(_timeProvider.Now.UtcDateTime);
            x.IsBeingSeeded.Should().BeFalse();
        });
    }

    [Fact]
    public async Task SeedAsync_FastWithExistingRecord_Skipped()
    {
        // arrange
        await Seed([_utc]);

        // act
        var result = await Seed([_amsterdam, _paris], SeedApplicationDatabaseMethod.Fast);

        // assert
        result.Should().BeEquivalentTo(new SeedResult());
        (await GetAll()).Should().ContainSingle().Which.IsDeleted.Should().BeFalse();
    }

    [Fact]
    public async Task SeedAsync_Unchanged_NothingUpdated()
    {
        // arrange
        await Seed([_amsterdam, _paris, _utc]);
        var before = await GetAll();
        _timeProvider.Now += TimeSpan.FromDays(1);

        // act
        var result = await Seed([_amsterdam, _paris, _utc]);

        // assert
        result.Should().BeEquivalentTo(new SeedResult { ReferenceCount = 3 });
        (await GetAll()).Should().BeEquivalentTo(before);
    }

    [Theory]
    [InlineData("bb", "Most areas")]
    [InlineData(null, "Most areas")]
    [InlineData("aa", "Other")]
    [InlineData("aa", null)]
    public async Task SeedAsync_CountryOrCommentsChanged_Updated(string? countryAlpha2, string? comments)
    {
        // arrange
        await Seed([_amsterdam, _utc]);
        _timeProvider.Now += TimeSpan.FromDays(1);

        // act
        var result = await Seed([_amsterdam with { CountryAlpha2 = countryAlpha2, Comments = comments }, _utc]);

        // assert
        result.Should().BeEquivalentTo(new SeedResult { ReferenceCount = 2, Updates = 1 });
        var timeZone = (await GetAll()).Should().ContainSingle(x => x.Name == _amsterdam.Name).Subject;
        (timeZone.CountryId, timeZone.Comments).Should().Be((countryAlpha2 switch { "aa" => _countryId1, "bb" => _countryId2, _ => null }, comments));
        timeZone.ModifiedOn.Should().Be(_timeProvider.Now.UtcDateTime).And.BeAfter(timeZone.CreatedOn);
    }

    [Fact]
    public async Task SeedAsync_MissingThenReturned_SoftDeletedOnceThenRestored()
    {
        // arrange
        await Seed([_amsterdam, _utc]);
        var id = (await GetAll()).Single(x => x.Name == _amsterdam.Name).Id;
        var deletedOn = _timeProvider.Now.UtcDateTime;

        // act
        var resultDeleted = await Seed([_utc]);
        _timeProvider.Now += TimeSpan.FromDays(1);
        var resultStillMissing = await Seed([_utc]);
        var deleted = (await GetAll()).Single(x => x.Id == id);
        var listed = await new ListIanaTimeZonesRequestHandler(NullLogger<ListIanaTimeZonesRequestHandler>.Instance, DbContext).Handle(new ListIanaTimeZonesRequest(), TestContext.Current.CancellationToken);
        var resultRestored = await Seed([_amsterdam, _utc]);
        var restored = (await GetAll()).Single(x => x.Id == id);

        // assert
        resultDeleted.Should().BeEquivalentTo(new SeedResult { ReferenceCount = 1, Deletes = 1 });
        resultStillMissing.Should().BeEquivalentTo(new SeedResult { ReferenceCount = 1 });
        (deleted.DeletedOn, deleted.DeletedById).Should().Be((deletedOn, _by.Id));
        deleted.IsBeingSeeded.Should().BeFalse();
        listed.Value.Items.Select(x => x.Name).Should().Equal(_utc.Name); // tested here, because the integration tests of the handler run as the database user of the api, who can't delete one
        resultRestored.Should().BeEquivalentTo(new SeedResult { ReferenceCount = 2, Updates = 1 });
        restored.IsDeleted.Should().BeFalse();
        (await DbContext.IanaTimeZones.WhereNotDeleted().CountAsync(TestContext.Current.CancellationToken)).Should().Be(2);
    }

    // the code of a country that no longer exists can be used again
    [Fact]
    public async Task SeedAsync_DeletedCountryWithTheSameCode_CountryThatIsNotDeletedUsed()
    {
        // arrange
        var deleted = NewCountry(3.ToGuid(), isoId: 3, "aa");
        deleted.DeletedOn = _timeProvider.Now.UtcDateTime;
        DbContext.Iso3166Countries.Add(deleted);
        await DbContext.SaveChangesAsync(TestContext.Current.CancellationToken);

        // act
        await Seed([_amsterdam]);

        // assert
        (await GetAll()).Should().ContainSingle().Which.CountryId.Should().Be(_countryId1);
    }

    [Fact]
    public async Task SeedAsync_UnknownCountry_Fails()
    {
        // act
        var act = () => Seed([_amsterdam with { CountryAlpha2 = "zz" }]);

        // assert
        await act.Should().ThrowAsync<InvalidOperationException>().WithMessage("*'zz'*Europe/Amsterdam*");
    }

    [Fact]
    public async Task SeedAsync_NoCountriesThenCountries_SeededWithoutCountryThenUpdated()
    {
        // arrange
        await DbContext.Iso3166Countries.WhereNotDeleted().ExecuteDeleteAsync(TestContext.Current.CancellationToken);

        // act
        await Seed([_amsterdam]);
        var without = await GetAll();
        DbContext.Iso3166Countries.Add(NewCountry(_countryId1, isoId: 1, "aa"));
        await DbContext.SaveChangesAsync(TestContext.Current.CancellationToken);
        await Seed([_amsterdam]);

        // assert
        without.Should().ContainSingle().Which.CountryId.Should().BeNull();
        (await GetAll()).Should().ContainSingle().Which.CountryId.Should().Be(_countryId1);
    }

    private Iso3166Country NewCountry(Guid id, int isoId, string alpha2)
    {
        var country = new Iso3166Country { Id = id, IsoId = isoId, Alpha2 = alpha2, Alpha3 = $"{alpha2}a", Name = $"Country {alpha2}" };
        country.SetCreatedAndModifiedBy(_by, on: _timeProvider.Now.UtcDateTime);
        return country;
    }

    private Task<SeedResult> Seed(IEnumerable<IanaTimeZoneRecord> records, SeedApplicationDatabaseMethod method = SeedApplicationDatabaseMethod.Full)
        => new IanaTimeZonesSeeder(DbContext, NullLogger<IanaTimeZonesSeeder>.Instance, _timeProvider).SeedAsync(records, by: _by, method: method, batchSize: 2, cancellationToken: TestContext.Current.CancellationToken);

    private Task<List<IanaTimeZone>> GetAll() => DbContext.IanaTimeZones.IncludingDeletedUnchecked().OrderBy(x => x.Name).ToListAsync(TestContext.Current.CancellationToken);

    private sealed class SettableTimeProvider : TimeProvider
    {
        public DateTimeOffset Now { get; set; } = new(2026, 12, 9, 15, 5, 0, TimeSpan.Zero);
        public override DateTimeOffset GetUtcNow() => Now;
    }
}
