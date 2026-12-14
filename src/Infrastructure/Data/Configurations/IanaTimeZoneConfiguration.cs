using Desic.Domain.IanaTimeZones;
using Desic.Domain.Iso3166Countries;
using Desic.Infrastructure.Data.Configurations.Extensions;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Desic.Infrastructure.Data.Configurations;

internal class IanaTimeZoneConfiguration(DatabaseFacade databaseFacade) : IEntityTypeConfiguration<IanaTimeZone>
{
    private readonly DatabaseFacade _databaseFacade = databaseFacade;

    public void Configure(EntityTypeBuilder<IanaTimeZone> builder)
    {
        var schema = _databaseFacade.SupportsSchemas() ? ApplicationDbContext.RefSchema : null;
        builder.ToTable(nameof(ApplicationDbContext.IanaTimeZones), schema);
        var columnOrder = builder.ConfigureSeedableSoftDeletableEntity(_databaseFacade);
        builder.Property(x => x.Name).IsRequired().HasMaxLength(IanaTimeZone.MaxLengthName).HasColumnOrder(++columnOrder);
        builder.Property(x => x.CountryId).HasColumnOrder(++columnOrder);
        builder.Property(x => x.Comments).HasMaxLength(IanaTimeZone.MaxLengthComments).HasColumnOrder(++columnOrder);
        builder.HasIndex(x => x.Name).IsUnique();
        builder.HasOne<Iso3166Country>().WithMany().HasForeignKey(x => x.CountryId).OnDelete(DeleteBehavior.ClientNoAction);
    }
}
