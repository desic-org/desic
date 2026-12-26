using Desic.Domain.SystemStatuses;
using Desic.Infrastructure.Data.Configurations.Extensions;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Desic.Infrastructure.Data.Configurations;

internal class SystemStatusConfiguration(DatabaseFacade databaseFacade) : IEntityTypeConfiguration<SystemStatus>
{
    private readonly DatabaseFacade _databaseFacade = databaseFacade;

    public void Configure(EntityTypeBuilder<SystemStatus> builder)
    {
        var schema = _databaseFacade.SupportsSchemas() ? ApplicationDbContext.AppSchema : null;
        builder.ToTable(nameof(ApplicationDbContext.SystemStatuses), schema);
        var columnOrder = builder.ConfigureModifiableEntity(_databaseFacade);
        builder.Property(x => x.Mode).IsRequired().HasColumnOrder(++columnOrder);
        builder.Property(x => x.Message).HasMaxLength(SystemStatus.MaxLengthMessage).HasColumnOrder(++columnOrder);
    }
}
